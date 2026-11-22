using System.Collections.Generic;
using UnityEngine.UI;

namespace TrentiniCheats.UI
{
    /// <summary>
    /// Enquanto um campo de texto do mod tem foco, o jogo não pode reagir ao teclado
    /// (1–4 trocam o departamento, Delete/Esc fecham janelas, WASD/setas movem a câmera).
    /// Usa o mesmo mecanismo do jogo ao renomear o hospital: UIState.Dialog. O tipo de
    /// diálogo ativo vira None, porque com Dialog + Enter o jogo confirma o diálogo da vez
    /// (salvar, carregar...) e com None ele não faz nada.
    /// </summary>
    internal static class TextInputGuard
    {
        private static readonly List<InputField> Fields = new List<InputField>();
        private static bool _engaged;
        private static UIState _previousState;
        private static DialogType _previousDialog;
        private static bool _previousCamera;

        public static void Register(InputField field)
        {
            Fields.Add(field);
        }

        public static void Tick()
        {
            bool typing = false;
            for (int i = Fields.Count - 1; i >= 0; i--)
            {
                InputField field = Fields[i];
                if (field == null)
                {
                    Fields.RemoveAt(i); // destruído junto com a cena
                }
                else if (field.isFocused)
                {
                    typing = true;
                }
            }
            if (typing && !_engaged)
            {
                Engage();
            }
            else if (!typing && _engaged)
            {
                Release();
            }
        }

        private static void Engage()
        {
            UIStateManager ui = UIStateManager.GetInstance();
            if (ui == null)
            {
                return;
            }
            _previousState = ui.GetState();
            ui.SetState(UIState.Dialog);
            if (InGameMenuController.Instance != null)
            {
                _previousDialog = InGameMenuController.Instance.m_activeDialogType;
                InGameMenuController.Instance.m_activeDialogType = DialogType.None;
            }
            if (CameraController.sm_instance != null)
            {
                _previousCamera = CameraController.sm_instance.m_enabled;
                CameraController.sm_instance.m_enabled = false;
            }
            _engaged = true;
        }

        private static void Release()
        {
            _engaged = false;
            UIStateManager ui = UIStateManager.GetInstance();
            // Só desfaz o que ainda é nosso: se o jogo mudou o estado nesse meio-tempo, respeita.
            if (ui != null && ui.GetState() == UIState.Dialog)
            {
                ui.SetState(_previousState);
            }
            if (InGameMenuController.Instance != null && InGameMenuController.Instance.m_activeDialogType == DialogType.None)
            {
                InGameMenuController.Instance.m_activeDialogType = _previousDialog;
            }
            if (CameraController.sm_instance != null && !CameraController.sm_instance.m_enabled)
            {
                CameraController.sm_instance.m_enabled = _previousCamera;
            }
        }
    }
}
