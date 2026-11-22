using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Reputação e convênios: travar prestígio, desbloquear convênios, concluir o objetivo atual
    /// de cada convênio (recebe a recompensa) e concluir o objetivo de missão/desafio.
    /// </summary>
    internal static class ReputationCheats
    {
        public static ConfigEntry<bool> LockPrestige;
        public static ConfigEntry<float> PrestigeStars;

        public static void Bind(ConfigFile config)
        {
            LockPrestige = config.Bind("Hospital", "TravarPrestigio", false,
                "Mantém o prestígio do hospital e de cada departamento no valor abaixo.");
            PrestigeStars = config.Bind("Hospital", "PrestigioEstrelas", 5f,
                new ConfigDescription("Estrelas de prestígio (0 a 5) quando travado.", new AcceptableValueRange<float>(0f, 5f)));
            EventHandler apply = (s, e) => Recalculate();
            LockPrestige.SettingChanged += apply;
            PrestigeStars.SettingChanged += apply;
        }

        // ------------------------------------------------------------ prestígio

        /// <summary>Estrelas atuais do hospital (0–5), ou -1 fora de uma partida.</summary>
        public static float CurrentStars
        {
            get
            {
                Hospital hospital = Hospital.Instance;
                return hospital != null && hospital.m_state != null && hospital.m_state.m_dailyStatistics != null
                    ? hospital.m_state.m_dailyStatistics.m_reputation * 5f
                    : -1f;
            }
        }

        private static void Recalculate()
        {
            if (Hospital.Instance != null && Hospital.Instance.m_state != null && DayTime.Instance != null)
            {
                Hospital.Instance.UpdateCurrentStatistics();
            }
        }

        /// <summary>
        /// O jogo recalcula o prestígio a cada atualização de estatística (média dos departamentos +
        /// eventos, saldo e convênios). Travado, o Postfix põe o valor escolhido no hospital e em
        /// cada departamento (os requisitos de convênio olham o do departamento).
        /// </summary>
        [HarmonyPatch(typeof(Hospital), nameof(Hospital.UpdateCurrentStatistics))]
        private static class UpdateCurrentStatisticsPatch
        {
            private static void Postfix(Hospital __instance)
            {
                if (!LockPrestige.Value || __instance.m_state == null || __instance.m_state.m_dailyStatistics == null)
                {
                    return;
                }
                float reputation = Mathf.Clamp(PrestigeStars.Value, 0f, 5f) / 5f;
                __instance.m_state.m_dailyStatistics.m_reputation = reputation;
                foreach (Department department in __instance.m_departments)
                {
                    DailyStatistics today = department.m_departmentPersistentData.m_todaysStatistics;
                    if (today != null)
                    {
                        today.m_reputation = reputation;
                    }
                }
            }
        }

        // ------------------------------------------------------------ convênios

        private static IEnumerable<InsuranceCompany> Companies()
        {
            InsuranceManager manager = InsuranceManager.Instance;
            if (manager == null || manager.m_state == null)
            {
                yield break;
            }
            foreach (InsuranceCompany company in manager.m_state.m_insuranceCompanies)
            {
                if (!company.m_hidden && !company.m_gameDBInsuranceCompany.Entry.Deprecated)
                {
                    yield return company;
                }
            }
        }

        public static int LockedCompanies()
        {
            int count = 0;
            foreach (InsuranceCompany company in Companies())
            {
                if (!company.IsAvailable()) count++;
            }
            return count;
        }

        /// <summary>Marca todos os requisitos como cumpridos; assinar o contrato continua sendo na tela de convênios.</summary>
        public static int UnlockAllCompanies()
        {
            int count = 0;
            foreach (InsuranceCompany company in Companies())
            {
                if (company.IsAvailable())
                {
                    continue;
                }
                for (int i = 0; i < company.m_requirementsPassed.Count; i++)
                {
                    company.m_requirementsPassed[i] = true;
                }
                if (company.m_gameDBInsuranceCompany.Entry.AlwaysAvailable)
                {
                    company.SetContracted(true);
                    company.CalculatePatientCounts(yesterdaysPrestige: true);
                }
                count++;
                Plugin.Log.LogInfo("Convênio desbloqueado: " + company.m_gameDBInsuranceCompany.Entry.DatabaseID);
            }
            if (count > 0 && HospitalManagementPanelController.Instance != null && HospitalManagementPanelController.Instance.gameObject.activeInHierarchy)
            {
                HospitalManagementPanelController.Instance.UpdateInsurance();
            }
            return count;
        }

        private static InsuranceCompany _forcedCompany;
        private static GameDBInsuranceCompanyRequirement _forcedRequirement;

        /// <summary>
        /// Conclui o objetivo atual de cada convênio contratado pelo caminho do próprio jogo:
        /// durante uma chamada do CheckObjectives, o requisito desse objetivo conta como cumprido.
        /// O jogo mostra a notificação, aplica a recompensa e passa ao próximo objetivo.
        /// </summary>
        public static int CompleteCompanyObjectives()
        {
            int count = 0;
            foreach (InsuranceCompany company in Companies())
            {
                GameDBInsuranceCompanyObjective[] objectives = company.m_gameDBInsuranceCompany.Entry.Objectives;
                if (!company.IsContracted() || objectives == null || company.m_activeObjective >= objectives.Length)
                {
                    continue;
                }
                int before = company.m_activeObjective;
                _forcedCompany = company;
                _forcedRequirement = objectives[before].Requirement;
                try
                {
                    company.CheckObjectives(InsuranceCheckMode.IMMEDIATE);
                }
                finally
                {
                    _forcedCompany = null;
                    _forcedRequirement = null;
                }
                if (company.m_activeObjective > before)
                {
                    count++;
                    Plugin.Log.LogInfo("Objetivo de convênio concluído: " + company.m_gameDBInsuranceCompany.Entry.DatabaseID + " #" + before);
                }
            }
            return count;
        }

        [HarmonyPatch(typeof(InsuranceCompany), "IsRequirementPassed")]
        private static class IsRequirementPassedPatch
        {
            private static bool Prefix(InsuranceCompany __instance, GameDBInsuranceCompanyRequirement requirement, ref bool __result)
            {
                if (_forcedCompany != null && __instance == _forcedCompany && requirement == _forcedRequirement)
                {
                    __result = true;
                    return false;
                }
                return true;
            }
        }

        // ------------------------------------------------------------ objetivo de missão/desafio

        private static readonly HashSet<GlobalScriptObjective> Forced = new HashSet<GlobalScriptObjective>();

        /// <summary>Primeiro objetivo ainda não cumprido da missão, ou null (sandbox não tem objetivos).</summary>
        public static GlobalScriptObjective CurrentObjective()
        {
            GlobalScriptManager manager = GlobalScriptManager.GetInstance();
            if (manager == null || Hospital.Instance == null)
            {
                return null;
            }
            int total = manager.GetTotalObjectiveCount();
            for (int i = 0; i < total; i++)
            {
                GlobalScriptObjective objective = manager.GetObjective(i);
                if (objective != null && !objective.IsCompleted())
                {
                    return objective;
                }
            }
            return null;
        }

        public static string CompleteMissionObjective()
        {
            GlobalScriptObjective objective = CurrentObjective();
            if (objective == null)
            {
                return Strings.Get("HSP_NO_OBJECTIVE");
            }
            Forced.Add(objective);
            Plugin.Log.LogInfo("Objetivo de missão concluído: " + objective.GetType().Name);
            return Strings.Format("HSP_OBJECTIVE_DONE", objective.GetText());
        }

        /// <summary>Postfix no IsCompleted de cada tipo de objetivo do jogo (todos sobrescrevem o método).</summary>
        [HarmonyPatch]
        private static class IsCompletedPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type type in typeof(GlobalScriptObjective).Assembly.GetTypes())
                {
                    if (type.IsAbstract || !typeof(GlobalScriptObjective).IsAssignableFrom(type))
                    {
                        continue;
                    }
                    MethodInfo method = AccessTools.DeclaredMethod(type, nameof(GlobalScriptObjective.IsCompleted));
                    if (method != null)
                    {
                        yield return method;
                    }
                }
            }

            private static void Postfix(GlobalScriptObjective __instance, ref bool __result)
            {
                if (!__result && Forced.Contains(__instance))
                {
                    __result = true;
                }
            }
        }
    }
}
