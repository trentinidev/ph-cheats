using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>Aba Equipe: traços, agência grátis, contratação personalizada e treinamento.</summary>
    internal static class StaffCheats
    {
        public const int MaxSkill = 5;

        public static ConfigEntry<bool> FreeAgency;

        public static void Bind(ConfigFile config)
        {
            FreeAgency = config.Bind("Equipe", "AgenciaGratis", false,
                "Trocar candidatos (2.500) e revelar traços (1.000) na agência sem cobrar.");
            LockMorale = config.Bind("Equipe", "TravarMoral", false, "Satisfação de todos os funcionários sempre em 100 (eficiência máxima pela moral).");
            LockMorale.SettingChanged += (s, e) => RefreshAllMorale();
        }

        public static string Name(GameDBPerk perk) => StringTable.GetInstance().GetLocalizedText(perk.DatabaseID.ToString());

        // ------------------------------------------------------------ traços

        public static List<Perk> Perks(Entity employee)
        {
            PerkComponent perks = employee != null ? employee.GetComponent<PerkComponent>() : null;
            return perks != null ? perks.m_perkSet.m_perks : new List<Perk>();
        }

        /// <summary>Traços que o jogo permite para o cargo do funcionário (positivos e negativos), menos os que ele já tem.</summary>
        public static List<GameDBPerk> AddablePerks(Entity employee)
        {
            var result = new List<GameDBPerk>();
            if (employee == null || employee.GetComponent<EmployeeComponent>() == null)
            {
                return result;
            }
            var positive = new Dictionary<GameDBPerk, bool>();
            var negative = new Dictionary<GameDBPerk, bool>();
            PerkSet.CreateAllowedEmployeePerkSet(employee, positive, negative);
            PerkSet current = employee.GetComponent<PerkComponent>().m_perkSet;
            foreach (GameDBPerk perk in positive.Keys)
            {
                if (perk != null && !current.HasPerk(perk.DatabaseID.ToString())) result.Add(perk);
            }
            foreach (GameDBPerk perk in negative.Keys)
            {
                if (perk != null && !current.HasPerk(perk.DatabaseID.ToString())) result.Add(perk);
            }
            return result;
        }

        public static void AddPerk(Entity employee, GameDBPerk perk)
        {
            PerkSet set = employee.GetComponent<PerkComponent>().m_perkSet;
            if (!set.HasPerk(perk.DatabaseID.ToString()))
            {
                set.m_perks.Add(new Perk(perk) { m_hidden = false });
                Plugin.Log.LogInfo("Traço " + perk.DatabaseID + " adicionado a " + Unstuck.DisplayName(employee));
            }
        }

        public static void RemovePerk(Entity employee, Perk perk)
        {
            employee.GetComponent<PerkComponent>().m_perkSet.m_perks.Remove(perk);
            Plugin.Log.LogInfo("Traço " + perk.m_perk.Entry.DatabaseID + " removido de " + Unstuck.DisplayName(employee));
        }

        // ------------------------------------------------------------ treinamento

        /// <summary>
        /// Leva ao máximo: nível subido pelo próprio AddExperiencePoints (que dá as especializações
        /// como no jogo), todas as habilidades em 5 e treinamento em andamento concluído.
        /// </summary>
        public static void MaxOut(Entity employee)
        {
            EmployeeComponent component = employee.GetComponent<EmployeeComponent>();
            if (component == null)
            {
                return;
            }
            RaiseLevel(component, MaxLevel(employee));
            SkillSet skills = component.m_state.m_skillSet;
            foreach (Skill skill in skills.m_qualifications)
            {
                skill.m_level = MaxSkill;
            }
            if (skills.m_specialization1 != null) skills.m_specialization1.m_level = MaxSkill;
            if (skills.m_specialization2 != null) skills.m_specialization2.m_level = MaxSkill;
            TrainingData training = component.m_state.m_trainingData;
            if (training != null)
            {
                training.m_trainingSkillsToTrain.Clear();
                training.m_trainingRemainingHours = 0;
            }
        }

        public static int MaxOutDepartment(Department department)
        {
            int count = 0;
            DepartmentPersistentData data = department.m_departmentPersistentData;
            foreach (List<EntityIDPointer<Entity>> list in new[] { data.m_doctors, data.m_nurses, data.m_labSpecialists, data.m_civilianEmployees })
            {
                if (list == null) continue;
                foreach (EntityIDPointer<Entity> pointer in list)
                {
                    Entity e = pointer.GetEntity();
                    if (e != null)
                    {
                        MaxOut(e);
                        count++;
                    }
                }
            }
            Plugin.Log.LogInfo("Treinamento máximo no departamento: " + count + " funcionários.");
            return count;
        }

        public static int MaxLevel(Entity employee) => employee.GetComponent<BehaviorDoctor>() != null ? 5 : 3;

        private static void RaiseLevel(EmployeeComponent component, int target)
        {
            for (int guard = 0; guard < 10 && component.m_state.m_level < target; guard++)
            {
                int before = component.m_state.m_level;
                // Pontos de sobra: o jogo aplica a taxa de aprendizado e traços, então dobra o necessário.
                component.AddExperiencePoints(component.GetPointsNeededForNextLevel() * 3 + 100);
                if (component.m_state.m_level == before)
                {
                    break;
                }
            }
        }

        // ------------------------------------------------------------ v1.1: promover, clonar, moral

        public static string Promote(Entity employee)
        {
            EmployeeComponent component = employee != null ? employee.GetComponent<EmployeeComponent>() : null;
            if (component == null)
            {
                return Strings.Get("STF_SELECT_STAFF");
            }
            int before = component.m_state.m_level;
            if (before >= MaxLevel(employee))
            {
                return Strings.Format("STF_MAX_LEVEL", Unstuck.DisplayName(employee));
            }
            RaiseLevel(component, before + 1);
            Plugin.Log.LogInfo("Promover: " + Unstuck.DisplayName(employee) + " " + before + " -> " + component.m_state.m_level);
            return Strings.Format("STF_PROMOTED", Unstuck.DisplayName(employee), component.m_state.m_level);
        }

        /// <summary>
        /// Contrata uma cópia: um candidato da agência do mesmo cargo, no mesmo departamento, ganha o
        /// nível, o salário, as habilidades (com as especializações) e os traços do original.
        /// O Hire do jogo usa o departamento ativo, então ele vira o do original durante a contratação.
        /// </summary>
        public static string Clone(Entity original)
        {
            EmployeeComponent source = original != null ? original.GetComponent<EmployeeComponent>() : null;
            Department department = source != null && source.m_state.m_department != null ? source.m_state.m_department.GetEntity() : null;
            if (source == null || department == null)
            {
                return Strings.Get("STF_SELECT_STAFF");
            }
            Role role = Roles(department).Find(r => r.Type == source.m_state.m_employeeType);
            if (role == null || role.Candidates.Count == 0)
            {
                return Strings.Get("STF_NO_CANDIDATE");
            }
            Entity copy = role.Candidates[0];
            EmployeeComponent target = copy.GetComponent<EmployeeComponent>();

            SkillSet from = source.m_state.m_skillSet;
            SkillSet to = target.m_state.m_skillSet;
            to.m_qualifications = new List<Skill>();
            foreach (Skill skill in from.m_qualifications)
            {
                to.m_qualifications.Add(CopySkill(skill));
            }
            to.m_specialization1 = CopySkill(from.m_specialization1);
            to.m_specialization2 = CopySkill(from.m_specialization2);

            List<Perk> perks = copy.GetComponent<PerkComponent>().m_perkSet.m_perks;
            perks.Clear();
            foreach (Perk perk in original.GetComponent<PerkComponent>().m_perkSet.m_perks)
            {
                perks.Add(new Perk(perk.m_perk.Entry) { m_hidden = false });
            }
            target.m_state.m_level = source.m_state.m_level;
            target.m_state.m_hiredLevel = source.m_state.m_level;
            target.m_state.m_points = 0;
            target.m_state.m_salary = source.m_state.m_salary;

            EntityIDPointer<Department> previousActive = Hospital.Instance.m_activeDepartment;
            Shift previousShift = HiringManager.Instance.m_shift;
            Hospital.Instance.m_activeDepartment = department;
            HiringManager.Instance.m_shift = source.m_state.m_shift;
            HiringManager.Instance.HiredCharacter = copy;
            try
            {
                HiringManager.Instance.Hire(department, Hospital.Instance.GetGroundFloor(), MapScriptInterface.Instance.GetRandomSpawnPosition());
            }
            finally
            {
                Hospital.Instance.m_activeDepartment = previousActive;
                HiringManager.Instance.m_shift = previousShift;
            }
            Plugin.Log.LogInfo("Clonar: " + Unstuck.DisplayName(original) + " -> " + Unstuck.DisplayName(copy));
            return Strings.Format("STF_CLONED", Unstuck.DisplayName(original), Unstuck.DisplayName(copy));
        }

        private static Skill CopySkill(Skill skill) => skill == null ? null : new Skill(skill.m_gameDBSkill.Entry, skill.m_level);

        public static ConfigEntry<bool> LockMorale;

        /// <summary>Todos os funcionários do hospital, ou só de um departamento.</summary>
        public static List<Entity> Staff(Department only = null)
        {
            var list = new List<Entity>();
            if (Hospital.Instance == null)
            {
                return list;
            }
            foreach (Department department in Hospital.Instance.m_departments)
            {
                if (only != null && department != only)
                {
                    continue;
                }
                DepartmentPersistentData data = department.m_departmentPersistentData;
                foreach (List<EntityIDPointer<Entity>> group in new[] { data.m_doctors, data.m_nurses, data.m_labSpecialists, data.m_civilianEmployees })
                {
                    if (group == null) continue;
                    foreach (EntityIDPointer<Entity> pointer in group)
                    {
                        Entity e = pointer.GetEntity();
                        if (e != null && e.GetComponent<EmployeeComponent>() != null) list.Add(e);
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// Moral agora: tira os modificadores negativos de satisfação (o jogo volta a pôr os que
        /// continuarem valendo). Para ficar sempre no máximo, use a trava.
        /// </summary>
        public static int BoostMorale(List<Entity> employees)
        {
            int count = 0;
            foreach (Entity e in employees)
            {
                MoodComponent mood = e.GetComponent<MoodComponent>();
                if (mood == null) continue;
                var negative = new List<string>();
                foreach (GameDBPointer<GameDBSatisfactionModifier> modifier in mood.m_state.m_satisfactionModifiers)
                {
                    if (modifier.Entry != null && modifier.Entry.Value < 0) negative.Add(modifier.Entry.DatabaseID.ToString());
                }
                foreach (string id in negative)
                {
                    mood.RemoveSatisfactionModifier(id);
                }
                mood.UpdateTotalSatisfaction();
                count++;
            }
            Plugin.Log.LogInfo("Moral: modificadores negativos tirados de " + count + " funcionário(s).");
            return count;
        }

        private static void RefreshAllMorale()
        {
            foreach (Entity e in Staff())
            {
                MoodComponent mood = e.GetComponent<MoodComponent>();
                if (mood != null) mood.UpdateTotalSatisfaction();
            }
        }

        /// <summary>Trava: o total de satisfação de todo funcionário fica em 100 (eficiência máxima pela moral).</summary>
        [HarmonyPatch(typeof(MoodComponent), nameof(MoodComponent.UpdateTotalSatisfaction))]
        private static class MoralePatch
        {
            private static void Postfix(MoodComponent __instance)
            {
                if (LockMorale != null && LockMorale.Value && __instance.m_entity != null && __instance.m_entity.GetComponent<EmployeeComponent>() != null)
                {
                    __instance.m_totalSatisfaction = 100;
                }
            }
        }

        // ------------------------------------------------------------ agência

        /// <summary>Um cargo oferecido pela agência no departamento ativo (lista de candidatos do jogo).</summary>
        public sealed class Role
        {
            public LopitalTypes Type;
            public List<Entity> Candidates;
        }

        private static readonly FieldInfo[] CandidateLists = Array.FindAll(typeof(AvailableCharacters).GetFields(BindingFlags.Public | BindingFlags.Instance),
            f => f.FieldType == typeof(List<Entity>));

        public static Department ActiveDepartment()
        {
            return Hospital.Instance != null && Hospital.Instance.m_activeDepartment != null ? Hospital.Instance.m_activeDepartment.GetEntity() : null;
        }

        public static List<Role> Roles(Department department)
        {
            var roles = new List<Role>();
            if (department == null || HiringManager.Instance == null)
            {
                return roles;
            }
            GameDBDepartment type = department.GetDepartmentType();
            if (!HiringManager.Instance.m_availableCharacters.ContainsKey(type))
            {
                return roles;
            }
            AvailableCharacters available = HiringManager.Instance.m_availableCharacters[type];
            foreach (FieldInfo field in CandidateLists)
            {
                var list = field.GetValue(available) as List<Entity>;
                if (list != null && list.Count > 0 && list[0] != null && list[0].GetComponent<EmployeeComponent>() != null)
                {
                    roles.Add(new Role { Type = list[0].GetComponent<EmployeeComponent>().m_state.m_employeeType, Candidates = list });
                }
            }
            return roles;
        }

        /// <summary>
        /// Contrata direto: pega um candidato da agência do cargo escolhido, ajusta nível e traços
        /// e chama o HiringManager.Hire do jogo (posto de trabalho, uniforme, validação do
        /// departamento). Ele chega andando pela borda do mapa, como num dia normal.
        /// </summary>
        public static string Hire(Department department, Role role, int level, Shift shift, List<GameDBPerk> perks, bool clearNegative)
        {
            if (department == null || role == null || role.Candidates.Count == 0)
            {
                return Strings.Get("STF_NO_CANDIDATE");
            }
            Entity candidate = role.Candidates[0];
            EmployeeComponent employee = candidate.GetComponent<EmployeeComponent>();
            PerkSet set = candidate.GetComponent<PerkComponent>().m_perkSet;
            if (clearNegative)
            {
                set.m_perks.RemoveAll(p => p.m_perk.Entry.PerkType == PerkType.NEGATIVE && !p.m_perk.Entry.NotRemovable);
            }
            foreach (GameDBPerk perk in perks)
            {
                AddPerk(candidate, perk);
            }
            foreach (Perk perk in set.m_perks)
            {
                perk.m_hidden = false;
            }
            Floor ground = Hospital.Instance.GetGroundFloor();
            Vector2i position = MapScriptInterface.Instance.GetRandomSpawnPosition();
            Shift previousShift = HiringManager.Instance.m_shift;
            HiringManager.Instance.m_shift = shift;
            HiringManager.Instance.HiredCharacter = candidate;
            try
            {
                HiringManager.Instance.Hire(department, ground, position);
            }
            finally
            {
                HiringManager.Instance.m_shift = previousShift;
            }
            // Nível depois do Hire: subir para 4 dá a 2ª especialização, que depende do
            // departamento do funcionário, e o candidato só ganha departamento ao ser contratado.
            RaiseLevel(employee, Mathf.Clamp(level, 1, MaxLevel(candidate)));
            employee.m_state.m_hiredLevel = employee.m_state.m_level;
            Plugin.Log.LogInfo("Contratação personalizada: " + Unstuck.DisplayName(candidate) + " (" + role.Type + ", nível " + employee.m_state.m_level + ")");
            return Strings.Format("STF_HIRED", Unstuck.DisplayName(candidate));
        }

    }
}
