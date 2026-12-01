using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiriSquat
{
    // 모든 씬에서 아이패드 리모컨이 동작하게 하는 자동 설치기.
    // JS(firebase_link.js, pose_runner.js)는 이름이 "MiriBridge"인 오브젝트로 SendMessage를 보낸다.
    // 원래 SquatStation 씬에만 있어서 intro / AIGym / GXStudio에서는 받을 곳이 없었다.
    // 씬을 불러올 때 MiriBridge가 없으면 만들고, 어느 씬이든 RemoteMirror를 붙여 화면 버튼을 아이패드에 비춘다.
    public static class BridgeBootstrap
    {
        const string BridgeName = "MiriBridge";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(); // 첫 씬은 sceneLoaded보다 이 함수가 늦게 불릴 수 있어 직접 한 번 부른다
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        static void Ensure()
        {
            var bridge = GameObject.Find(BridgeName);
            if (bridge == null)
            {
                bridge = new GameObject(BridgeName);
                bridge.AddComponent<RemoteBridge>();
                bridge.AddComponent<RecordStore>();
                bridge.AddComponent<PoseBridge>();
                Debug.Log($"[BridgeBootstrap] '{SceneManager.GetActiveScene().name}' 씬에 MiriBridge를 만들었습니다.");
            }
            if (bridge.GetComponent<RemoteMirror>() == null) bridge.AddComponent<RemoteMirror>();
        }
    }
}
