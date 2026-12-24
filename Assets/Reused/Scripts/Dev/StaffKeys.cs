using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MiriSquat
{
    // P3-6: 직원용 숨은 단축키 (어르신은 사용하지 않음)
    // F1: 처음(idle)으로 | F2: 근전도 기준값 재보정(주먹 쥐기 중이면 다시 맞추기) | F3: DebugOverlay 토글 | F4: 센서 단계 건너뛰기(주먹 쥐기 센서 붙이기 포함) | 1~5: 아이패드 대신 선택
    public class StaffKeys : MonoBehaviour
    {
        [Header("▼ [연결 참조 (비워도 같은 오브젝트/씬에서 자동 탐색)]")]
        [SerializeField] ExperienceFlow flow;
        [SerializeField] RemoteBridge remoteBridge;
        [SerializeField] DebugOverlay debugOverlay;

        void Awake()
        {
            if (flow == null) flow = GetComponent<ExperienceFlow>() ?? FindFirstObjectByType<ExperienceFlow>();
            if (remoteBridge == null) remoteBridge = GetComponent<RemoteBridge>() ?? RemoteBridge.Instance;
            if (debugOverlay == null) debugOverlay = GetComponent<DebugOverlay>() ?? FindFirstObjectByType<DebugOverlay>();
        }

        void Update()
        {
            if (remoteBridge == null) remoteBridge = RemoteBridge.Instance;

            if (WasPressed(StaffKey.F1))
            {
                if (flow != null) flow.GoIdle();
            }
            else if (WasPressed(StaffKey.F2))
            {
                if (flow != null) flow.RecalibrateEmg();
            }
            else if (WasPressed(StaffKey.F3))
            {
                if (debugOverlay != null) debugOverlay.Toggle();
            }
            else if (WasPressed(StaffKey.F4))
            {
                if (flow != null) flow.SkipSensorStep();
            }
            else if (WasPressed(StaffKey.Digit1)) TriggerOption(0);
            else if (WasPressed(StaffKey.Digit2)) TriggerOption(1);
            else if (WasPressed(StaffKey.Digit3)) TriggerOption(2);
            else if (WasPressed(StaffKey.Digit4)) TriggerOption(3);
            else if (WasPressed(StaffKey.Digit5)) TriggerOption(4);
        }

        void TriggerOption(int index)
        {
            if (remoteBridge != null)
                remoteBridge.TriggerOptionByIndex(index);
        }

        enum StaffKey { F1, F2, F3, F4, Digit1, Digit2, Digit3, Digit4, Digit5 }

        static bool WasPressed(StaffKey key)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            switch (key)
            {
                case StaffKey.F1:     return kb.f1Key.wasPressedThisFrame;
                case StaffKey.F2:     return kb.f2Key.wasPressedThisFrame;
                case StaffKey.F3:     return kb.f3Key.wasPressedThisFrame;
                case StaffKey.F4:     return kb.f4Key.wasPressedThisFrame;
                case StaffKey.Digit1: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                case StaffKey.Digit2: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                case StaffKey.Digit3: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                case StaffKey.Digit4: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
                case StaffKey.Digit5: return kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame;
                default:              return false;
            }
#else
            switch (key)
            {
                case StaffKey.F1:     return Input.GetKeyDown(KeyCode.F1);
                case StaffKey.F2:     return Input.GetKeyDown(KeyCode.F2);
                case StaffKey.F3:     return Input.GetKeyDown(KeyCode.F3);
                case StaffKey.F4:     return Input.GetKeyDown(KeyCode.F4);
                case StaffKey.Digit1: return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                case StaffKey.Digit2: return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
                case StaffKey.Digit3: return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
                case StaffKey.Digit4: return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
                case StaffKey.Digit5: return Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5);
                default:              return false;
            }
#endif
        }
    }
}
