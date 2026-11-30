using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Sorteia diagnósticos que o hospital consegue tratar agora, no mesmo esquema do jogo
    /// (BehaviorPatient.TryToCreateMedicalCondition): primeiro um departamento aberto, pelo
    /// PatientGenerationWeight; depois uma doença, pelos pesos do próprio departamento.
    /// Tudo vem do banco, então departamentos de mods (HAO etc.) entram sozinhos.
    ///
    /// "Tratável" =
    ///  - o departamento da doença existe, está aberto e aceita pacientes (salas e equipe mínimas);
    ///  - cada sintoma principal tem pelo menos um exame possível;
    ///  - cada tratamento da doença é possível.
    /// "Possível" = existe sala válida do tipo/etiqueta pedido, o equipamento obrigatório e
    /// alguém contratado com a qualificação exigida (basta um, como o jogo faz em HasAnySkill).
    /// </summary>
    internal sealed class TreatableDiagnoses
    {
        private static readonly FieldInfo ValuesField = typeof(WeightedRandomizer<GameDBMedicalCondition>)
            .GetField("m_values", BindingFlags.Instance | BindingFlags.NonPublic);

        private sealed class DepartmentInfo
        {
            public Department Department;
            public readonly HashSet<GameDBRoomType> RoomTypes = new HashSet<GameDBRoomType>();
            public readonly HashSet<string> RoomTags = new HashSet<string>();
            public readonly HashSet<string> ObjectTags = new HashSet<string>();
        }

        private sealed class Candidate
        {
            public Department Department;
            public int DepartmentWeight;
            public readonly List<KeyValuePair<GameDBMedicalCondition, int>> Conditions = new List<KeyValuePair<GameDBMedicalCondition, int>>();
            public int ConditionTotal;
        }

        private readonly List<DepartmentInfo> _departments = new List<DepartmentInfo>();
        private readonly List<EmployeeComponent> _doctors = new List<EmployeeComponent>();
        private readonly List<EmployeeComponent> _nurses = new List<EmployeeComponent>();
        private readonly List<EmployeeComponent> _labSpecialists = new List<EmployeeComponent>();
        private readonly Dictionary<GameDBProcedure, bool> _procedureCache = new Dictionary<GameDBProcedure, bool>();
        private readonly Dictionary<GameDBMedicalCondition, bool> _conditionCache = new Dictionary<GameDBMedicalCondition, bool>();
        private readonly Dictionary<PatientMobility, List<Candidate>> _candidates = new Dictionary<PatientMobility, List<Candidate>>();

        /// <summary>Fotografa o hospital agora (salas, equipamentos, equipe). Barato o bastante para cada leva.</summary>
        public static TreatableDiagnoses Snapshot()
        {
            var result = new TreatableDiagnoses();
            result.Index();
            return result;
        }

        public GameDBMedicalCondition Pick(PatientMobility mobility)
        {
            List<Candidate> candidates = CandidatesFor(mobility);
            if (candidates.Count == 0)
            {
                return null;
            }
            int total = 0;
            foreach (Candidate c in candidates)
            {
                total += c.DepartmentWeight;
            }
            int roll = Random.Range(0, total);
            Candidate chosen = candidates[candidates.Count - 1];
            foreach (Candidate c in candidates)
            {
                if (roll < c.DepartmentWeight)
                {
                    chosen = c;
                    break;
                }
                roll -= c.DepartmentWeight;
            }
            roll = Random.Range(0, chosen.ConditionTotal);
            foreach (KeyValuePair<GameDBMedicalCondition, int> pair in chosen.Conditions)
            {
                if (roll < pair.Value)
                {
                    return pair.Key;
                }
                roll -= pair.Value;
            }
            return chosen.Conditions[chosen.Conditions.Count - 1].Key;
        }

        /// <summary>Quantas doenças diferentes podem sair agora, e de quantos departamentos.</summary>
        public void Count(PatientMobility mobility, out int conditions, out int departments)
        {
            List<Candidate> candidates = CandidatesFor(mobility);
            var distinct = new HashSet<GameDBMedicalCondition>();
            foreach (Candidate c in candidates)
            {
                foreach (KeyValuePair<GameDBMedicalCondition, int> pair in c.Conditions)
                {
                    distinct.Add(pair.Key);
                }
            }
            conditions = distinct.Count;
            departments = candidates.Count;
        }

        // ------------------------------------------------------------------

        private void Index()
        {
            foreach (Department department in Hospital.Instance.m_departments)
            {
                DepartmentPersistentData data = department.m_departmentPersistentData;
                if (department.IsClosed())
                {
                    continue;
                }
                var info = new DepartmentInfo { Department = department };
                foreach (EntityIDPointer<Room> pointer in data.m_rooms)
                {
                    Room room = pointer.GetEntity();
                    if (room == null || (room.m_roomPersistentData.m_valid != RoomValidity.OK && room.m_roomPersistentData.m_valid != RoomValidity.MISSING_STAFF))
                    {
                        continue;
                    }
                    GameDBRoomType type = room.m_roomPersistentData.m_roomType.Entry;
                    info.RoomTypes.Add(type);
                    if (type.Tags != null)
                    {
                        foreach (string tag in type.Tags)
                        {
                            info.RoomTags.Add(tag);
                        }
                    }
                }
                foreach (EntityIDPointer<TileObject> pointer in data.m_objects)
                {
                    TileObject tileObject = pointer.GetEntity();
                    GameDBObject definition = tileObject != null && tileObject.m_state.m_gameDBObject != null ? tileObject.m_state.m_gameDBObject.Entry : null;
                    if (definition != null && definition.Tags != null)
                    {
                        foreach (string tag in definition.Tags)
                        {
                            info.ObjectTags.Add(tag);
                        }
                    }
                }
                _departments.Add(info);
                AddStaff(data.m_doctors, _doctors);
                AddStaff(data.m_nurses, _nurses);
                AddStaff(data.m_labSpecialists, _labSpecialists);
            }
        }

        private static void AddStaff(List<EntityIDPointer<Entity>> pointers, List<EmployeeComponent> into)
        {
            foreach (EntityIDPointer<Entity> pointer in pointers)
            {
                Entity entity = pointer.GetEntity();
                EmployeeComponent employee = entity != null ? entity.GetComponent<EmployeeComponent>() : null;
                if (employee != null)
                {
                    into.Add(employee);
                }
            }
        }

        private List<Candidate> CandidatesFor(PatientMobility mobility)
        {
            List<Candidate> list;
            if (_candidates.TryGetValue(mobility, out list))
            {
                return list;
            }
            list = new List<Candidate>();
            foreach (DepartmentInfo info in _departments)
            {
                Department department = info.Department;
                GameDBDepartment type = department.GetDepartmentType();
                WeightedRandomizer<GameDBMedicalCondition> randomizer;
                if (mobility == PatientMobility.MOBILE)
                {
                    if (!department.AcceptsOutpatients())
                    {
                        continue;
                    }
                    // Mesma escolha do jogo: departamento sem internação usa a lista "de clínica".
                    randomizer = department.AcceptsInpatients() ? type.DiagnosisRandomizerMobile : type.DiagnosisRandomizerClinic;
                }
                else
                {
                    if (!department.AcceptsInpatients())
                    {
                        continue;
                    }
                    randomizer = type.DiagnosisRandomizerImmobile;
                }
                int weight = type.PatientGenerationWeight;
                if (WorldEventManager.Instance != null && WorldEventManager.Instance.IsDepartmentModifierActive(type))
                {
                    weight = (int)(weight * WorldEventManager.Instance.GetDepartmentModifier());
                }
                if (weight <= 0 || randomizer == null || randomizer.Count == 0)
                {
                    continue;
                }
                var candidate = new Candidate { Department = department, DepartmentWeight = weight };
                foreach (KeyValuePair<GameDBMedicalCondition, int> pair in Entries(randomizer))
                {
                    if (pair.Value > 0 && pair.Key != null && !pair.Key.Disabled && IsTreatable(pair.Key))
                    {
                        candidate.Conditions.Add(pair);
                        candidate.ConditionTotal += pair.Value;
                    }
                }
                if (candidate.Conditions.Count > 0)
                {
                    list.Add(candidate);
                }
            }
            _candidates[mobility] = list;
            return list;
        }

        /// <summary>Lê os pares (doença, peso) do WeightedRandomizer do jogo (lista privada de limiares acumulados).</summary>
        private static IEnumerable<KeyValuePair<GameDBMedicalCondition, int>> Entries(WeightedRandomizer<GameDBMedicalCondition> randomizer)
        {
            var values = ValuesField != null ? ValuesField.GetValue(randomizer) as IList : null;
            if (values == null)
            {
                yield break;
            }
            int previous = 0;
            foreach (object pair in values)
            {
                var data = (GameDBMedicalCondition)pair.GetType().GetField("m_data").GetValue(pair);
                int threshold = (int)pair.GetType().GetField("m_probabilityThreshold").GetValue(pair);
                yield return new KeyValuePair<GameDBMedicalCondition, int>(data, threshold - previous);
                previous = threshold;
            }
        }

        /// <summary>A doença é tratável no hospital agora (mesmo critério do sorteio).</summary>
        public bool IsTreatable(GameDBMedicalCondition condition)
        {
            bool result;
            if (_conditionCache.TryGetValue(condition, out result))
            {
                return result;
            }
            result = CheckCondition(condition);
            _conditionCache[condition] = result;
            return result;
        }

        private bool CheckCondition(GameDBMedicalCondition condition)
        {
            // Departamento dono da doença: precisa existir, estar aberto e funcionando.
            if (condition.DepartmentRef != null && condition.DepartmentRef.Entry != null)
            {
                bool found = false;
                foreach (DepartmentInfo info in _departments)
                {
                    if (info.Department.GetDepartmentType() == condition.DepartmentRef.Entry &&
                        (info.Department.AcceptsOutpatients() || info.Department.AcceptsInpatients()))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }

            // Exames: cada sintoma principal precisa de ao menos um exame possível.
            if (condition.Symptoms != null)
            {
                foreach (GameDBSymptomRules rules in condition.Symptoms)
                {
                    GameDBSymptom symptom = rules.GameDBSymptomRef != null ? rules.GameDBSymptomRef.Entry : null;
                    if (symptom == null || !symptom.IsMainSymptom || symptom.Examinations == null || symptom.Examinations.Length == 0)
                    {
                        continue;
                    }
                    bool any = false;
                    foreach (DatabaseEntryRef<GameDBExamination> exam in symptom.Examinations)
                    {
                        if (exam != null && exam.Entry != null && IsPossible(exam.Entry.Procedure))
                        {
                            any = true;
                            break;
                        }
                    }
                    if (!any)
                    {
                        return false;
                    }
                }
            }

            // Tratamentos: todos os da doença.
            if (condition.Treatments != null)
            {
                foreach (DatabaseEntryRef<GameDBTreatment> treatment in condition.Treatments)
                {
                    if (treatment != null && treatment.Entry != null && !IsPossible(treatment.Entry.Procedure))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private bool IsPossible(GameDBProcedure procedure)
        {
            if (procedure == null)
            {
                return true;
            }
            bool result;
            if (_procedureCache.TryGetValue(procedure, out result))
            {
                return result;
            }
            result = CheckProcedure(procedure);
            _procedureCache[procedure] = result;
            return result;
        }

        private bool CheckProcedure(GameDBProcedure procedure)
        {
            bool needsRoom = !procedure.AllowedOutsideOfRoom &&
                ((procedure.RequiredRoomTypes != null && procedure.RequiredRoomTypes.Length > 0) ||
                 (procedure.RequiredRoomTags != null && procedure.RequiredRoomTags.Length > 0));

            // Sala e equipamento: precisa de um departamento que tenha os dois.
            bool place = false;
            foreach (DepartmentInfo info in _departments)
            {
                if (needsRoom && !HasRoom(info, procedure))
                {
                    continue;
                }
                if (!HasEquipment(info, procedure))
                {
                    continue;
                }
                place = true;
                break;
            }
            if (!place)
            {
                return false;
            }

            return HasQualified(_doctors, procedure.RequiredDoctorQualifications)
                && HasQualified(_nurses, procedure.RequiredNurseQualifications)
                && HasQualified(_labSpecialists, procedure.RequiredStatLabQualificationRef);
        }

        private static bool HasRoom(DepartmentInfo info, GameDBProcedure procedure)
        {
            if (procedure.RequiredRoomTypes != null)
            {
                foreach (DatabaseEntryRef<GameDBRoomType> type in procedure.RequiredRoomTypes)
                {
                    if (type != null && type.Entry != null && info.RoomTypes.Contains(type.Entry))
                    {
                        return true;
                    }
                }
            }
            if (procedure.RequiredRoomTags != null)
            {
                foreach (string tag in procedure.RequiredRoomTags)
                {
                    if (info.RoomTags.Contains(tag))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool HasEquipment(DepartmentInfo info, GameDBProcedure procedure)
        {
            if (procedure.RequiredEquipment == null)
            {
                return true;
            }
            foreach (RequiredEquipment equipment in procedure.RequiredEquipment)
            {
                if (equipment != null && !equipment.EquipmentOptional && !string.IsNullOrEmpty(equipment.Tag) && !info.ObjectTags.Contains(equipment.Tag))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool HasQualified(List<EmployeeComponent> staff, DatabaseEntryRef<GameDBSkill>[] skills)
        {
            if (skills == null || skills.Length == 0)
            {
                return true;
            }
            foreach (EmployeeComponent employee in staff)
            {
                if (employee.HasAnySkill(skills))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasQualified(List<EmployeeComponent> staff, DatabaseEntryRef<GameDBSkill> skill)
        {
            if (skill == null || skill.Entry == null)
            {
                return true;
            }
            foreach (EmployeeComponent employee in staff)
            {
                if (employee.HasSkill(skill.Entry))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
