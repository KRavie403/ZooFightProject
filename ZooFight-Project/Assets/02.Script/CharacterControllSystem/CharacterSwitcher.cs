using UnityEngine;
using UnityEngine.UI;

public class CharacterSwitcher : MonoBehaviour
{
    public GameObject[] characterPrefabs;           // 캐릭터 프리팹 배열
    public Vector3 spawnPoint = Vector3.zero;    // 캐릭터가 스폰될 위치

    private int _curIndex = 0;                    // 현재 캐릭터 인덱스
    [SerializeField]private GameObject currentCharacter;    // 현재 활성화된 캐릭터

    [SerializeField]private Button _rightButton; 
    [SerializeField]private Button _leftButton;
    [SerializeField]private Button _selectButton;       // 캐릭터 선택 버튼

    private BackendGameData _gameData;                  // 이벤트를 해제할 때 쓸 참조 (씬이 끝날 때 Inst를 새로 만들지 않게)

    private void Awake()
    {
        _gameData = BackendGameData.Inst;
        _gameData.onGameDataLoadEvent.AddListener(UpdateGameData);
        if (currentCharacter != null)
        {
            spawnPoint = currentCharacter.transform.position;
        }

    }
    private void OnDestroy()
    {
        // BackendGameData는 씬이 바뀌어도 남으므로, 사라진 메뉴에서 캐릭터를 만들지 않게 해제한다
        if (_gameData != null) _gameData.onGameDataLoadEvent.RemoveListener(UpdateGameData);
    }

    private void Start()
    {
        // 처음 캐릭터를 스폰 (이미 불러온 값이 있으면 그 캐릭터로)
        _curIndex = GetSavedIndex();
        SpawnCharacter(_curIndex);

        //// 버튼 클릭 이벤트에 메서드 연결
        //_rightButton.onClick.AddListener(OnRightButtonClick);
        //_leftButton.onClick.AddListener(OnLeftButtonClick);
    }

    public void SelectCharacter()
    {
        //Gamemanaer.userCharacter = curIndex; // 캐릭터 번호 넘기기
        BackendGameData.Inst.UserGameData.character = _curIndex;
        BackendGameData.Inst.GameDataUpdate();

        Debug.Log($"저장 후 캐릭터 번호: {BackendGameData.Inst.UserGameData.character}");
    }

    public void OnRightButtonClick()
    {
        // 인덱스를 증가시키고 배열 크기를 넘어가면 0으로 설정
        _curIndex = (_curIndex + 1) % characterPrefabs.Length;
        SpawnCharacter(_curIndex);
    }

    public void OnLeftButtonClick()
    {
        // 인덱스를 감소시키고 0보다 작아지면 배열의 마지막 인덱스로 설정
        _curIndex = (_curIndex - 1 + characterPrefabs.Length) % characterPrefabs.Length;
        SpawnCharacter(_curIndex);
    }

    private void SpawnCharacter(int index)
    {
        Logger.Log($"캐릭터 변경: {index}");

        // 기존 캐릭터 삭제
        if (currentCharacter != null)
        {
            // 기존 캐릭터의 transform 값을 가져옴
            Vector3 oldPosition = currentCharacter.transform.position;
            Quaternion oldRotation = currentCharacter.transform.rotation;
            Vector3 oldScale = currentCharacter.transform.localScale;

            Destroy(currentCharacter);

            // 새로운 캐릭터 스폰
            currentCharacter = Instantiate(characterPrefabs[index], oldPosition, oldRotation);
            currentCharacter.transform.localScale = oldScale;  // 기존 스케일 값 적용
        }
        else
        {
            // 처음 스폰할 때는 spawnPoint 사용
            currentCharacter = Instantiate(characterPrefabs[index], spawnPoint, Quaternion.identity);
        }
    }

    public void UpdateGameData()
    {
        // 저장된 캐릭터를 화면에도 보여 준다. 번호만 바꾸면 보이는 캐릭터와 선택 버튼으로 저장되는 캐릭터가 달라진다
        _curIndex = GetSavedIndex();
        SpawnCharacter(_curIndex);
        Debug.Log($"업데이트 된 캐릭터 번호: {_curIndex}");
    }

    // 저장된 캐릭터 번호. 목록 범위를 벗어나면 0번
    private int GetSavedIndex()
    {
        int saved = BackendGameData.Inst.UserGameData.character;
        return saved >= 0 && saved < characterPrefabs.Length ? saved : 0;
    }
}
