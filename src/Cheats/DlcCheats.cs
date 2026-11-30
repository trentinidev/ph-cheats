using System;
using BepInEx.Configuration;
using GLib;
using HarmonyLib;
using Lopital;
using UnityEngine;

namespace TrentiniCheats.Cheats
{
    /// <summary>
    /// Aba DLCs (v1.1, Etapa 3): detectar as DLCs, multiplicador de vendas (Hospital Services) e
    /// surto (Infectious Diseases).
    ///
    /// Vendas: a loja de presentes, a farmácia e a comida pagam por Department.Pay de dentro de um
    /// método de estado do script do procedimento. O Prefix desses três métodos marca "venda em
    /// andamento" e o Prefix do Department.Pay multiplica só enquanto a marca está ligada; assim
    /// o pagamento dos pacientes (BehaviorPatient.Leave, SendHome) não é tocado.
    ///
    /// Surto: o paciente infeccioso internado fora da infectologia chama
    /// WorldEventManager.StartGlobalEvent(OUTBREAK, ..., patient, ...) em HospitalizationComponent.Update.
    /// "Sem contágio" bloqueia só essa chamada (com paciente); eventos sorteados no início do dia
    /// (sem paciente) e o "Forçar surto" do mod passam normalmente.
    /// </summary>
    internal static class DlcCheats
    {
        public const string OutbreakEvent = "DLC_WORLD_EVENT_DISEASE_OUTBREAK";
        public const float MaxSalesMultiplier = 20f;

        public static ConfigEntry<float> SalesMultiplier;
        public static ConfigEntry<bool> NoContagion;

        private static int _saleDepth;

        public static void Bind(ConfigFile config)
        {
            SalesMultiplier = config.Bind("DLCs", "MultiplicadorVendas", 1f,
                new ConfigDescription("Hospital Services: multiplica o que a loja de presentes, a farmácia e a comida rendem (1 = normal).",
                    new AcceptableValueRange<float>(0f, MaxSalesMultiplier)));
            NoContagion = config.Bind("DLCs", "SemContagio", false,
                "Infectious Diseases: paciente infeccioso internado fora da infectologia não dispara surto.");
        }

        // ------------------------------------------------------------ detecção

        public enum Dlc { HospitalServices, InfectiousDiseases, Traumatology, DoctorMode }

        public static readonly Dlc[] All = (Dlc[])Enum.GetValues(typeof(Dlc));

        /// <summary>Tweakable que só o XML da DLC cria (o jogo detecta assim em IsDLCInstalled).</summary>
        private static string Marker(Dlc dlc)
        {
            switch (dlc)
            {
                case Dlc.HospitalServices: return "DLC_ADMIN_PATHOLOGY_ENABLED";
                case Dlc.InfectiousDiseases: return "DLC_INFECTIOUS_DISEASES_ENABLED";
                case Dlc.Traumatology: return "DLC_TRAUMATOLOGY_ENABLED";
                default: return "DLC_DOC_MODE_MODE_ENABLED";
            }
        }

        /// <summary>null enquanto o banco do jogo não carregou.</summary>
        public static bool? IsInstalled(Dlc dlc)
        {
            Database db = Database.Instance;
            if (db == null || !db.Loaded)
            {
                return null;
            }
            try
            {
                return db.GetEntry<GameDBTweakableInt>(Marker(dlc)) != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------ vendas

        private static void BeginSale() => _saleDepth++;

        private static Exception EndSale(Exception exception)
        {
            _saleDepth = Math.Max(0, _saleDepth - 1);
            return exception;
        }

        [HarmonyPatch(typeof(DLCProcedureScriptGiftShop), "UpdateStateVendorGivingGifts")]
        private static class GiftShopPatch
        {
            private static void Prefix() => BeginSale();
            private static Exception Finalizer(Exception __exception) => EndSale(__exception);
        }

        [HarmonyPatch(typeof(DLCProcedureScriptPharmacy), "UpdateStatePharmacistPrescription")]
        private static class PharmacyPatch
        {
            private static void Prefix() => BeginSale();
            private static Exception Finalizer(Exception __exception) => EndSale(__exception);
        }

        [HarmonyPatch(typeof(ProcedureScriptNeedHunger), "UpdateStateUsingObject")]
        private static class FoodPatch
        {
            private static void Prefix() => BeginSale();
            private static Exception Finalizer(Exception __exception) => EndSale(__exception);
        }

        [HarmonyPatch(typeof(Department), nameof(Department.Pay))]
        private static class DepartmentPayPatch
        {
            private static bool Prefix(ref int amount)
            {
                if (_saleDepth <= 0 || amount <= 0)
                {
                    return true;
                }
                float multiplier = Mathf.Clamp(SalesMultiplier.Value, 0f, MaxSalesMultiplier);
                if (Mathf.Approximately(multiplier, 1f))
                {
                    return true;
                }
                amount = Mathf.RoundToInt(amount * multiplier);
                return amount > 0;
            }
        }

        // ------------------------------------------------------------ surto

        [HarmonyPatch(typeof(WorldEventManager), nameof(WorldEventManager.StartGlobalEvent))]
        private static class StartGlobalEventPatch
        {
            private static bool Prefix(string worldEventName, Entity patient)
            {
                if (!NoContagion.Value || patient == null || worldEventName != OutbreakEvent)
                {
                    return true;
                }
                Plugin.Log.LogInfo("Surto bloqueado (sem contágio): " + Unstuck.DisplayName(patient));
                return false;
            }
        }

        private static GameDBWorldEvent CurrentEvent
        {
            get
            {
                WorldEventManager manager = WorldEventManager.Instance;
                return manager != null && manager.m_state != null && manager.m_state.m_globalEvent != null
                    ? manager.m_state.m_globalEvent.Entry : null;
            }
        }

        public static bool OutbreakActive
        {
            get
            {
                GameDBWorldEvent current = CurrentEvent;
                return current != null && current.DatabaseID.ToString() == OutbreakEvent;
            }
        }

        public static int EventDaysLeft => WorldEventManager.Instance != null && WorldEventManager.Instance.m_state != null
            ? WorldEventManager.Instance.m_state.m_daysLeft : 0;

        /// <summary>Nome do evento mundial em andamento, ou null se não há nenhum.</summary>
        public static string CurrentEventName
        {
            get
            {
                GameDBWorldEvent current = CurrentEvent;
                if (current == null)
                {
                    return null;
                }
                string id = current.DatabaseID.ToString();
                string name = StringTable.GetInstance().GetLocalizedText(id);
                return string.IsNullOrEmpty(name) ? id : name;
            }
        }

        /// <summary>Começa um surto como o jogo faz. Se houver outro evento mundial, ele é encerrado antes.</summary>
        public static string ForceOutbreak()
        {
            if (IsInstalled(Dlc.InfectiousDiseases) != true || WorldEventManager.Instance == null)
            {
                return Strings.Get("DLC_NEEDS_INFECTIOUS");
            }
            if (OutbreakActive)
            {
                return Strings.Get("DLC_OUTBREAK_ALREADY");
            }
            WorldEventManager manager = WorldEventManager.Instance;
            if (CurrentEvent != null)
            {
                Plugin.Log.LogInfo("Forçar surto: encerrando o evento atual " + CurrentEvent.DatabaseID);
                manager.FinishGlobalEvent(true);
            }
            manager.StartGlobalEvent(OutbreakEvent, false, null, null);
            Plugin.Log.LogInfo("Surto forçado (" + manager.m_state.m_daysLeft + " dias, " + manager.GetInfectedStaffPercent() + "% da equipe)");
            return Strings.Format("DLC_OUTBREAK_STARTED", manager.m_state.m_daysLeft, manager.GetInfectedStaffPercent());
        }

        /// <summary>Encerra o surto em andamento; o jogo cura a equipe e avisa.</summary>
        public static string EndOutbreak()
        {
            if (!OutbreakActive)
            {
                return Strings.Get("DLC_NO_OUTBREAK");
            }
            WorldEventManager.Instance.FinishGlobalEvent(false);
            Plugin.Log.LogInfo("Surto encerrado pelo mod.");
            return Strings.Get("DLC_OUTBREAK_ENDED");
        }
    }
}
