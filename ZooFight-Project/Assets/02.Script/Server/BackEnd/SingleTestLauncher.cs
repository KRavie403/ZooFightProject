using UnityEngine;
using UnityEngine.SceneManagement;

/*
 * 개발용 싱글 테스트 런처 (01.Scenes/TestScenes/SingleTest 씬)
 * LoginScene을 거치지 않고, GameManager와 오프라인 매치 매니저를 만든 뒤 GameScene을 연다
 * 정식 빌드(에디터와 Development Build가 아닌 빌드)에서는 아무것도 하지 않는다
 */
public class SingleTestLauncher : MonoBehaviour
{
    [SerializeField] private string gameSceneName = "GameScene";
    // 스킬 테스트 창(T)에 표시할 아이템 아이콘 (10.ScriptableObject/SkillIconObjects)
    [SerializeField] private ItemInfo[] skillIcons;

    private void Start()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (FindObjectOfType<BackEndMatchManager>() != null)
        {
            // LoginScene에서 만든 매치 매니저가 남아 있으면 정식 흐름과 섞이므로 시작하지 않는다
            Debug.LogError("이미 BackEndMatchManager가 있어 싱글 테스트를 시작하지 않습니다. SingleTest 씬에서 바로 Play 하세요.");
            return;
        }

        // 정식 흐름에서는 LoginScene의 GameManager(DontDestroyOnLoad)를 GameScene에서 쓴다
        // GameScene의 GameManager 오브젝트는 비활성이므로, LoginScene과 같은 값으로 하나 만든다
        if (Gamemanager.Inst == null)
        {
            GameObject gameManagerObject = new GameObject("GameManager (SingleTest)");
            Gamemanager gameManager = gameManagerObject.AddComponent<Gamemanager>();
            gameManager.MaxTeamMember = 1;  // LoginScene의 GameManager 값
        }

        GameObject matchObject = new GameObject("BackEndMatchManager (SingleTest)");
        DontDestroyOnLoad(matchObject);
        BackEndMatchManager match = matchObject.AddComponent<BackEndMatchManager>();
        match.StartOfflineMatch();
        // F1 지시자 / F2 수행자 시점 전환
        matchObject.AddComponent<SingleTestRoleSwitcher>();
        // T 스킬(아이템) 테스트 창
        matchObject.AddComponent<SingleTestSkillPanel>().SetIcons(skillIcons);
        // F3 상대 팀 더미 생성·제거, F4 더미가 고른 아이템을 나에게 사용
        matchObject.AddComponent<SingleTestDummy>();

        if (match.IsOfflineMode == false)
        {
            Debug.LogError("싱글 테스트 모드를 시작하지 못했습니다.");
            return;
        }

        SceneManager.LoadScene(gameSceneName);
#else
        Debug.LogError("SingleTest 씬은 에디터와 Development Build에서만 사용할 수 있습니다.");
#endif
    }
}
