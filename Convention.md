# ZooFight 개발 컨벤션

ZooFight의 코드, 에셋, Git 규칙을 정리한 문서다. 2026-12 시점의 실제 코드(`ZooFight-Project/Assets/02.Script/`, C# 파일 172개)를 조사해 작성했다.
AI의 작업 절차와 권한은 [CLAUDE.md](CLAUDE.md)에 있다.

## 표기

각 규칙에는 다음 중 하나를 표시한다.

| 표시 | 의미 |
|---|---|
| **[확인]** | 기존 코드에서 일관되게 확인된 규칙. 새 코드도 따른다. |
| **[신규]** | 기존 코드에서는 일관되지 않지만, 새로 작성하는 코드에 적용하는 규칙. 기존 코드를 이 규칙에 맞추려고 고치지 않는다. |
| **[제안]** | 아직 팀이 결정하지 않은 규칙. 채택 전에는 강제하지 않으며 참고로만 사용한다. |

**기존 파일을 수정할 때는 그 파일에서 이미 쓰는 스타일을 우선한다.** [신규] 규칙은 새 파일이나 새로 추가하는 클래스에 적용한다.

---

## 1. 파일과 포맷

### 1-1. 인코딩과 줄바꿈
- **[확인]** 줄바꿈은 CRLF다(172개 파일 전부).
- **[확인]** 새 파일은 UTF-8로 저장한다(`.editorconfig`의 `charset = utf-8`).
- **[확인]** 기존 파일 중 20개는 UTF-8이 아니다(CP949 추정). 수정할 때 **원래 인코딩을 유지**하고, 한글이 깨지지 않았는지 확인한다. 인코딩 변환은 별도 작업으로 승인을 받는다.
  - 예: `ItemSystem/Item/Item_ToyHammer.cs`, `ItemSystem/RangeViewer.cs`, `UISystems/Exit.cs`, `Server/UI&ServerTest/Login/LoginBase.cs`, `CameraSystem/CharacterCamera.cs`

### 1-2. 들여쓰기와 중괄호
- **[확인]** 공백 4칸으로 들여쓴다.
- **[확인]** 중괄호는 Allman 스타일(여는 중괄호를 다음 줄에 쓴다)이다. 확인 결과 Allman 2,499곳, K&R 3곳이다.
- **[신규]** `if` 본문이 한 줄이어도 중괄호를 쓴다. 기존 코드에는 `if (...) return;` 형태가 섞여 있으며 고치지 않는다.

### 1-3. 파일 구성
- **[확인]** 네임스페이스를 쓰지 않는다(전역 네임스페이스). 예외는 `DataScripts`, `Protocol`, `Battlehub.Dispatcher` 3개뿐이다.
- **[확인]** MonoBehaviour와 ScriptableObject는 파일명과 클래스명이 같아야 한다(Unity 요구사항).
  - 기존 위반: `UISystems/Effects/ScreenEffectFitter.cs`의 클래스는 `ScreenEffectScaler`다. `KeyInputMapper.cs`에는 `KeyInputMapper` 클래스가 없다.
- **[확인]** 기존 코드는 enum, interface, 데이터 클래스를 관련 클래스 파일에 함께 둔다(예: `HitScan.cs`에 `Team`·`ScanType` enum과 `IHitScanTarget`, `ItemSystem.cs`에 `ItemCode`, `DataScripts.cs`에 메시지 클래스 여러 개).
- **[제안]** 새 enum과 interface는 별도 파일로 분리한다.
- **[확인]** 큰 클래스는 `partial`로 나눈다(예: `BackEndMatchManager` = `BackEndMatchManager.cs` + `BackEndMatch.cs` + `BackEndInGame.cs`, `MainMenuManager` + `RoomUI.cs`). 새로 나눌 때도 같은 방식을 쓴다.
- **[확인]** `#region`을 한국어 이름으로 사용한다. 써도 되고 안 써도 된다.

---

## 2. 네이밍

### 2-1. 확인된 규칙
- **[확인]** 클래스, 메서드, enum 타입은 PascalCase다.
- **[확인]** interface는 `I` 접두사를 붙인다(`IHitScanTarget`, `IObjectId`, `IItems`, `IRoute`, `IEffect`).
- **[확인]** 같은 계열의 클래스는 `분류_이름` 형식을 쓴다.
  - 아이템: `Item_BananaTrap`, `Item_Bomb`
  - 캐릭터 상태: `Character_Idle`, `Character_Jump`
  - 애니메이션: `Anim_Character`
  - 경로: `Route_Arc`, `Route_Straight`
- **[확인]** 스크립트 폴더는 `XxxSystem(s)` 단위로 나눈다: `CharacterControllSystem`, `ItemSystem`, `BattleSystems`, `PuzzleSystem`, `UISystems`, `SoundSystems`, `EffectSystem`, `CameraSystem` 등. 새 스크립트는 관련 시스템 폴더에 둔다.
- **[확인]** 상수는 대체로 `UPPER_SNAKE_CASE`다(`START_COUNT`, `MAX_HP`, `LOGIN`).

### 2-2. 혼재된 규칙 (기존 코드 그대로 둔다)
| 항목 | 기존 코드 현황 |
|---|---|
| private 필드 | `_camelCase` 51곳, `m_` 13곳, 접두사 없는 camelCase, `my` 접두사(`myTeam`, `myCode`) |
| public 필드 | PascalCase(`MoveSpeed`, `Value1`)와 camelCase(`masterVolumeSlider`, `isHost`)가 섞여 있다 |
| enum 타입 | `E` 접두사를 쓰지 않는다(`ItemCode`, `GameState`, `Team`). 소문자로 시작하는 `pState`, `pFunc`도 있다 |
| enum 값 | PascalCase가 기본이지만 `EffectCode`는 `E_` 접두사를 쓴다 |
| bool | `is` 접두사가 많다(`isHost`, `isOnline`, `IsGameEnd`) |
| 싱글톤 접근자 | `Inst`(`Singleton<T>`, `Gamemanager`), `GetInstance()`(`BackEndMatchManager`), `instance`(`BlockManager`, `ObjectPoolingManager`) |
| 매니저 파일명 | `Effectmanager.cs`, `Soundmanager.cs`, `UImanager.cs`, `Clientmanager`처럼 `manager`가 소문자인 경우가 있다 |

- 기존 식별자의 오타(`OnRecieve`, `Initate`, `Characater_ItemReady`, `MiinimapUI` 등)는 직렬화, 씬 연결, 호출자가 얽혀 있으므로 **이름을 바꾸지 않는다**. 같은 계열의 새 코드는 기존 이름을 그대로 호출한다.

### 2-3. 새 코드에 대한 규칙
- **[신규]** 매니저 클래스와 파일명은 `XxxManager` PascalCase로 쓴다.
- **[신규]** bool 필드와 프로퍼티는 `is`/`Is`, `has`/`Has`, `can`/`Can`으로 시작한다.
- **[제안]** private 필드는 `_camelCase`, public 프로퍼티는 PascalCase로 쓴다. 기존 코드에서 가장 많이 쓰는 접두사 방식이지만, 팀 확정이 필요하다.
- **[제안]** 새 enum 타입에 `E` 접두사를 붙일지 정한다. 현재는 붙이지 않는 것이 일관된 관례다.
- **[제안]** 메서드 이름 규칙: 초기화는 `Init~`, 값 변경은 `Set~`, UI 반영은 `Refresh~`. 기존 코드에는 `Initate`, `Initalize`, `SetX`가 섞여 있다.

---

## 3. 클래스 구성

- **[신규]** Inspector에서 할당하는 필드는 `[SerializeField] private`으로 선언한다. 기존 코드는 public 필드가 대부분이며 그대로 둔다.
  - `[SerializeField]`를 같은 줄에 쓰는 경우(64곳)와 다음 줄에 쓰는 경우(54곳)가 비슷하다. 어느 쪽을 쓸지는 **[제안]**으로 남긴다.
- **[신규]** Unity 이벤트 메서드(`Awake`, `Start`, `Update` 등)에는 접근 제한자를 쓴다. 기존 코드는 명시한 곳 157곳, 생략한 곳 98곳이다.
- **[신규]** 클래스 안의 선언 순서: 대리자/이벤트 필드 → 필드 → 프로퍼티 → Unity 이벤트 메서드 → 일반 메서드. Unity 이벤트 메서드는 호출 순서대로(`Awake` → `OnEnable` → `Start` → `Update` → `FixedUpdate` → `LateUpdate` → 충돌 → `OnDisable` → `OnDestroy`) 둔다.
- **[확인]** 데이터 전용 클래스(`[Serializable]`, 네트워크 메시지, JSON DTO)는 public 필드를 쓴다. `JsonUtility`가 public 필드만 직렬화하기 때문이다.
- **[제안]** Unity 템플릿 주석(`// Start is called before the first frame update`)과 빈 `Start`/`Update`는 새 파일에 남기지 않는다.

---

## 4. 아키텍처와 설계

### 4-1. 싱글톤
- **[확인]** MonoBehaviour 매니저는 `EssentialScript/Singleton.cs`의 `Singleton<T>`를 상속하고 `Inst`로 접근한다(21개 클래스).
  - `Inst`는 인스턴스가 없으면 `FindObjectOfType` → 새 GameObject 생성 순으로 처리하며, **null을 반환하지 않는다.**
  - 첫 인스턴스는 루트로 옮겨진 뒤 `DontDestroyOnLoad`가 된다. 중복 인스턴스는 GameObject째 제거된다.
- **[신규]** `Singleton<T>` 파생 클래스에서 `Awake`가 필요하면 `protected override void Awake()`로 선언하고 `base.Awake()`를 먼저 호출한다.
  - 기존 위반: `ClientInputManager`, `AudioBootStrapper`, `EffectManager`, `GraphicManager`(중복 제거와 등록이 되지 않는다).
- **[신규]** 새 싱글톤을 직접 구현하지 않는다. 다만 `Gamemanager`, `BackEndMatchManager`, `BackEndServerManager`, `WorldManager`, `BlockManager`, `ObjectPoolingManager`의 기존 자체 구현은 그대로 둔다.
- **[신규]** 씬에 배치되어야 동작하는 매니저(Inspector 참조가 필요한 매니저)에 `Inst`로 접근할 때는, 대상이 현재 씬에 배치되어 있는지 확인한다. 배치되어 있지 않으면 비어 있는 매니저가 자동 생성된다.
- **[신규]** `OnDisable`/`OnDestroy`/`OnApplicationQuit`에서 `Singleton<T>.Inst`에 접근하지 않는다. 종료 중에 새 GameObject가 생성될 수 있다.

### 4-2. 게임 흐름과 상태
- **[확인]** 게임 상태는 `Gamemanager.ChangeState(GameState)`로 바꾸고, 씬 전환은 `Gamemanager.ChangeScene(string)`을 쓴다. 씬 이름 상수는 `Gamemanager`에 있다.
- **[확인]** 캐릭터 상태는 `StateMachine` + `BaseState` + `Character_*` 구조다.
  - 상태마다 허용 동작을 `Dictionary<pFunc, ableFunc>`에 등록한다.
  - 전환은 `PlayerSM.ChangeState(p_States[pState.X])`로 한다.
  - 새 상태를 추가할 때는 `pState` 값, `Character_*` 클래스, `PlayerController.Start`의 등록을 함께 추가한다.
- **[확인]** 아이템은 `Items`를 상속한 `Item_*` 클래스다.
  - `ItemCode`로 식별하고, 값은 `Value1`~`Value5`에 담는다(각 값의 의미는 파일 상단 XML 주석에 적는다).
  - `ItemSystem`이 등록하고 지급하며, `ObjectPoolingManager`로 생성한다.
  - `ItemBase`/`TestItem`은 이전 구조이므로 확장하지 않는다.

### 4-3. 네트워크 (뒤끝)
- **[확인]** 인게임 메시지는 `BackEndMatchManager.GetInstance().SendDataToInGame<T>(msg)`로 보낸다.
  - JSON(`JsonUtility`)으로 직렬화해 UTF-8 바이트로 전송한다.
  - 서버는 **보낸 사람을 포함한 모든 클라이언트**에게 다시 보낸다.
- **[확인]** 수신은 `BackEndMatchManager.OnMatchRelay`에서 시작해 `PrevGameMessage` → `WorldManager.OnRecieve` → `BlockManager.OnRecieve` 순으로 전달된다.
- **[확인]** 권한:
  - 호스트(SuperGamer): 시작 카운트, 게임 타이머, 맵 ID, 키 이벤트 처리, 동기화 메시지
  - 각 클라이언트: 자기 이동(`C_MovementData`)과 아이템 사용. 수신 측은 자기가 보낸 메시지를 무시해야 한다.
- **[확인]** 메시지 체계는 `Protocol`(`Protocol.Type` + `Message` 상속)과 `DataScripts`(`DataTypes` + `BasicData` 상속) 두 가지가 공존한다.
  - **[제안]** 새 메시지를 어느 체계에 추가할지 팀이 결정해야 한다. 결정 전에는 같은 기능의 기존 메시지가 쓰는 체계를 따른다.
- **[신규]** 새 메시지를 추가할 때는 송신 지점, 수신 `switch`의 case, 자기 메시지 무시 여부, 호스트 전용 여부를 함께 구현하고 PR에 적는다.

### 4-4. 입력과 물리
- **[확인]** 입력은 레거시 `UnityEngine.Input`을 쓴다. 키 매핑은 `KeySetting.keys[KeyAction.X]`로 조회하고, `ClientInputManager`가 `Gamemanager.Inst.currentPlayer`를 조작한다.
  - 새 조작 키는 `KeyAction`에 추가하고 `KeySetting`의 기본값을 등록한다.
  - **[제안]** Input System으로 전환할지는 팀 결정 사항이다. 결정 전에는 Input System 코드를 새로 추가하지 않는다.
- **[확인]** 캐릭터와 블록 이동은 `transform.position`을 직접 바꾸는 방식이다. Rigidbody는 점프(`AddForce`)에만 쓴다. 기존 이동 방식을 Rigidbody로 바꾸지 않는다.
- **[제안]** 새로 만드는 물리 기반 동작은 `FixedUpdate`와 Rigidbody API를 쓴다.

---

## 5. 데이터 관리

- **[확인]** 오브젝트 ID 범위(`Gamemanager.cs`의 `IObjectId` 주석): 플레이어 100~999, 아이템 1000~9999, 블록 10000~99999.
- **[확인]** 코드 enum(`ItemCode`, `EffectCode`, `SoundCode`)은 분류별로 100 단위 구간을 나눠 번호를 매긴다. 새 값은 해당 구간 안에 추가하고, 기존 값의 숫자를 바꾸지 않는다. 숫자가 네트워크와 Inspector에 저장되어 있기 때문이다.
- **[확인]** 맵 데이터는 `Assets/Resources/MapData/Map{n}.json`이다.
  - 형식: `{"blocks":[{"blockNum","type","x","y","z"}]}`
  - `MapManager.LoadMapData`가 `Resources.Load<TextAsset>`와 `JsonUtility`로 읽는다.
  - 저장(`Map{index+1}`)과 로드(`Map{i}`)의 번호 체계가 다르므로 주의한다.
- **[확인]** 설정 저장 위치:
  | 설정 | 위치 |
  |---|---|
  | 키 설정 | PlayerPrefs `KeyBinding_{KeyAction}` |
  | 그래픽 | PlayerPrefs `DisplayMode`, `ResolutionIndex`, `Brightness` |
  | 사운드 | `Application.persistentDataPath/audioSettings.json` |
  - 기존 키 이름을 바꾸면 사용자 설정이 초기화되므로 바꾸지 않는다.
- **[확인]** 서버 데이터는 뒤끝 테이블 `USER_DATA`(`BackendGameData`)와 `MAP_DATA_1`(`BackendMapData`)이다.
- **[제안]** 수치 조정 데이터는 ScriptableObject(`Assets/10.ScriptableObject`)로 분리한다. 현재 사용 예는 `ItemInfo`(SkillIconObjects)와 `FontStyleData`뿐이다.

---

## 6. 이벤트와 비동기

### 6-1. 이벤트
- **[확인]** 전역 게임 이벤트는 `Gamemanager`의 정적 `Action`(`InGame`, `AfterInGame`, `OnGameReconnect` 등)이다. `Gamemanager`가 게임 시작 시 `delegate{}`를 대입해 초기화한다.
- **[확인]** 캐릭터 수치 변경은 `CharacterProperty`의 `UnityEvent<float>`로 알린다.
- **[신규]** `+=`, `AddListener`, `SceneManager.sceneLoaded` 구독은 `OnDisable` 또는 `OnDestroy`에서 반드시 해제한다.
  - 올바른 예: `WorldManager`의 `VictoryDecision.OnGameVictory`, `AudioManager`/`SettingsController`의 `sceneLoaded`
  - 정적 이벤트를 구독하는 객체는 씬을 넘어 남을 수 있으므로 특히 주의한다.
- **[확인]** 완료 콜백은 `UnityAction e = null` 매개변수 형태를 자주 쓴다.

### 6-2. 비동기
- **[확인]** UniTask(10개 파일)와 Coroutine(32개 파일)을 함께 쓴다. DOTween은 설치되어 있지 않다.
- **[신규]** 새 비동기 흐름(대기, 씬 로드, 서버 응답 대기)은 UniTask를 쓴다. 단순 반복 연출은 Coroutine을 써도 된다.
- **[신규]** 새 코드에서는 `async void` 대신 `async UniTaskVoid` + `.Forget()`을 쓴다. 오브젝트 수명에 묶인 작업에는 `this.GetCancellationTokenOnDestroy()` 또는 필드의 `CancellationTokenSource`를 넘긴다.
- **[신규]** 코루틴을 멈출 때는 `StartCoroutine`이 반환한 `Coroutine`을 필드에 저장했다가 `StopCoroutine`에 넘긴다. `StopCoroutine(Method())` 형태는 동작하지 않는다.
- **[확인]** 뒤끝 SDK 콜백에서 Unity API를 호출해야 하면 `Battlehub.Dispatcher`로 메인 스레드에 넘긴다(`BackEndMatchManager`의 사용 예 참고).
- **[제안]** 순서 제어에 문자열 `Invoke("Method", t)`를 새로 쓰지 않는다. 기존 호스트 시퀀스(`BackEndInGame.cs`)는 그대로 둔다.

---

## 7. 에러 처리와 로그

- **[확인]** 프로젝트 로거는 `Utility/Logger.cs`의 정적 `Logger.Log`/`LogWarning`/`LogError`다. `[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]`가 붙어 있어 릴리스 빌드에서는 호출 자체가 제거된다(`LogError` 포함).
- **[신규]** 새 디버그 로그는 `Logger`를 쓴다. 릴리스 빌드에서도 남아야 하는 오류는 `Debug.LogError`/`Debug.LogException`을 쓴다.
- **[신규]** `Update`, 폴링, 매 틱 경로에 로그를 추가하지 않는다.
- **[신규]** 로그 외의 동작(콜백 호출, 상태 변경)을 `#if DEBUG || UNITY_EDITOR` 블록 안에 넣지 않는다.
- **[신규]** 뒤끝 응답은 `IsSuccess()`로 확인한다. `int.Parse(GetStatusCode())`처럼 실패 시 예외가 나는 변환은 `TryParse`를 쓴다.
- **[신규]** `catch`에서 예외를 삼키지 않는다. 최소한 `Debug.LogException`으로 남긴다.
- **[확인]** Unity 객체는 `==`/`!=`로 null을 확인한다. `Singleton<T>.Inst`에는 null 체크가 의미 없다.
- **[신규]** `Dictionary` 조회 키가 네트워크에서 온 값이면 `TryGetValue`를 쓴다.

---

## 8. 리소스와 에셋

### 8-1. 폴더 구조 (`ZooFight-Project/Assets/`)
| 폴더 | 내용 |
|---|---|
| `01.Scenes` | 씬. 빌드 씬은 `LoginScene`, `MainMenuScene`, `GameScene`이고, 테스트 씬은 `TestScenes/`에 있다 |
| `02.Script` | 게임 스크립트(시스템별 폴더) |
| `03.Prefab` | 프리팹(Block, Player, Map 등) |
| `04.Animation` | 애니메이션 |
| `05.Maps` | 터레인 데이터 |
| `06.Image` | 이미지, UI 스프라이트 |
| `07.Resource` | RenderTexture, 아웃라인 머티리얼과 셰이더 |
| `08.Sounds` | 사운드 |
| `09.Models` | 모델 |
| `10.ScriptableObject` | SO 에셋 |
| `11.CineMachine` | Cinemachine 관련 에셋 |
| `12.JSON` | 비어 있음 |
| `13.Mod Assets` | 블러 셰이더와 머티리얼 |
| `Resources` | 런타임 로드 대상: `MapData/*.json`, `EffectPrefabs`, `ManagerObjs`, `BasicObjs` |
| `Plugins` | UniTask, ParrelSync |
| `TheBackend` | 뒤끝 SDK(수정 금지) |
| `EF`, `Character`, `Audio`, `Stylized Toon Pro`, `FluffyGroomingTool`, `Progress UI`, `TextMesh Pro`, `Rendering`, `Mod Assets`, `Scenes`, `TutorialInfo` | 외부 에셋이거나 번호 체계 밖의 폴더. 정리 기준은 미정이다 |

- **[확인]** 새 스크립트는 `02.Script/<시스템>/`에 둔다. `Assets` 루트에 스크립트를 두지 않는다(기존 예외: `BackendMapData.cs`, `LoadingProgressManager.cs`, `efftest2.cs`).
- **[제안]** 외부 에셋을 한 폴더(예: `20. External Assets`)로 모을지, 에셋 파일명에 접두사 규칙(`P_`, `M_`, `SFX_` 등)을 둘지 팀이 결정한다. 현재 프로젝트에는 이런 규칙이 없고 `New Prefab 1` 같은 이름도 있다.
- **[신규]** 새 GameObject, Prefab, 에셋에 `New Prefab`, `GameObject (1)` 같은 의미 없는 이름을 쓰지 않는다.

### 8-2. 런타임 리소스
- **[확인]** 반복 생성 오브젝트(이펙트, 아이템)는 `ObjectPoolingManager`(prefab 이름을 키로 사용)를 쓴다. 블록, 캐릭터, 스폰 아이템은 `Instantiate`를 쓴다.
- **[확인]** 이펙트는 `EffectManager.Inst` → `EffectPool` → `EffectPlayer` 경로로 재생하고, `EffectCode`로 식별한다.
- **[신규]** `Update`에서 `Find*`, `FindObjectOfType`, 반복 `GetComponent`를 호출하지 않는다. 초기화할 때 캐싱한다.
- **[제안]** 런타임에 Renderer 머티리얼 속성을 바꿀 때는 `MaterialPropertyBlock`을 쓴다. `sharedMaterial`이나 `fontSharedMaterial`을 런타임에 수정하면 에셋 원본이 바뀐다.

### 8-3. Unity YAML과 메타
- **[확인]** `.unity`, `.prefab`, `.asset`, `.meta`, `.mat`, `.anim`, `.controller`는 `.gitattributes`에서 `merge=unityyamlmerge`로 지정되어 있다. 충돌은 UnityYAMLMerge로 해결한다.
- **[확인]** `.meta`와 GUID를 보존한다. 파일을 옮기거나 이름을 바꿀 때는 Unity 에디터 안에서 한다.

---

## 9. 테스트

- **[확인]** 현재 자동화 테스트는 없다. Test Framework 1.1.33은 설치되어 있지만 테스트 asmdef와 테스트 코드가 없고, 게임 코드는 모두 `Assembly-CSharp`에 있다.
- **[확인]** 수동 테스트용 씬은 `01.Scenes/TestScenes/`에 있다(`TestServer`, `HitScanTest`, `EffectTest`, `ScriptTest` 등). 멀티플레이는 ParrelSync로 클라이언트를 복제해 확인한다.
- **[제안]** 테스트를 도입한다면 순수 C# 로직(맵 JSON 파싱, ID 범위, 메시지 직렬화)부터 EditMode 테스트로 시작한다. 게임 코드가 `Assembly-CSharp`에 있으므로 테스트 asmdef 구성 방식을 먼저 결정해야 한다.

---

## 10. Git

### 10-1. 브랜치 — [확인]
- `main`: 배포 기준
- `develop`: 통합 브랜치
- 작업자 브랜치: `feature-<이니셜>`(`feature-Y`, `feature-G`, `Feature-L`), 그리고 `Server`
- 흐름: 작업자 브랜치 → `develop`(PR 또는 머지) → `main`(PR). 저장소는 `KRavie403/ZooFightProject`이다.
- **[제안]** 작업 단위 브랜치(예: `feature-Y/아이템동기화`)를 도입할지 팀이 결정한다.

### 10-2. 커밋 메시지
- **[확인]** 최근 300개 커밋에서 `타입: 설명` 형식이 가장 많다. `updated:` 56, `feat:` 51, `fix:` 7, `Add:` 5, `Fix:` 4 순이며, 형식 없이 한국어만 쓴 메시지도 있다.
- **[신규]** 새 커밋은 `타입: 설명` 형식으로 쓴다. 설명은 한국어로 하고 무엇을 바꿨는지 쓴다.
- **[제안]** 타입 목록과 대소문자를 확정한다. 예: `feat`, `fix`, `refactor`, `asset`, `docs`, `chore`, 소문자로 통일. `updated:`를 계속 쓸지도 결정이 필요하다.

### 10-3. PR
- **[확인]** PR은 GitHub에서 작업자 브랜치 → `develop`, `develop` → `main`으로 연다.
- **[제안]** PR 본문 형식:
  ```markdown
  ## 작업 내용
  - 변경 사항과 목적

  ## 변경 에셋
  - 수정한 Scene / Prefab / SO (없으면 없음)

  ## 테스트
  - 실제로 확인한 항목 (컴파일, 테스트 씬, ParrelSync 멀티 확인 등)

  ## 확인 필요
  - Inspector 설정, 직접 확인하지 못한 항목
  ```

### 10-4. 커밋 대상
- **[확인]** `.gitignore`에 따라 `Library/`, `Temp/`, `Obj/`, `Build/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln`은 커밋하지 않는다.
  - `UserSettings/`는 이미 추적되고 있어 변경이 `git status`에 나타나지만, 커밋에 포함하지 않는다.
- **[신규]** 하나의 커밋이나 PR에는 하나의 작업만 담는다. 작업과 무관한 씬과 프리팹 변경을 섞지 않는다.
