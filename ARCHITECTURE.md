# ZooFight 아키텍처

이 문서는 ZooFight의 **현재 구현 상태**를 설명한다. 설계 목표가 아니라 코드에서 확인한 내용을 적는다.
- 기준: 2026-12-18, `feature-Y` 작업 트리(미커밋 변경 포함)
- 경로는 별도 표시가 없으면 `ZooFight-Project/Assets/02.Script/` 기준이다.
- 알려진 결함은 [KNOWN_ISSUES.md](KNOWN_ISSUES.md), 코드 규칙은 [Convention.md](Convention.md)에 있다.
- 코드를 바꿔 이 문서와 달라지면 이 문서도 함께 고친다.

---

## 1. 전체 구조

```
[뒤끝 서버] ⇄ BackEndServerManager / BackEndMatchManager (DDOL, LoginScene에서 생성)
                         │  OnMatchRelay (모든 인게임 메시지)
                         ▼
      PrevGameMessage → WorldManager.OnRecieve → BlockManager.OnRecieve
                         │                          │
                         ▼                          ▼
                 PlayerController(들)          맵 블록 배치
                         ▲
ClientInputManager ──────┘  (레거시 Input → currentPlayer 조작 → 서버로 송신)

Gamemanager (DDOL): GameState, 씬 전환, 정적 이벤트, currentPlayer
```

- 서버 통신, 게임 상태, 입력, 캐릭터가 `Gamemanager.Inst`, `BackEndMatchManager.GetInstance()`, `WorldManager.Inst`를 통해 서로 직접 참조한다. 인터페이스나 이벤트 버스 같은 중간 계층은 없다.
- `Gamemanager.Inst`는 17개 파일에서 130번 참조된다. 가장 많이 참조하는 곳은 `ClientInputManager`, `VictoryDecision`, `WorldManager`다.

---

## 2. 씬과 매니저 배치

빌드 씬은 `LoginScene` → `MainMenuScene` → `GameScene` 3개다. 아래 표는 스크립트 guid로 `.unity` 파일을 검색한 결과다.

| 씬 | 배치된 주요 스크립트 |
|---|---|
| **LoginScene** | `BackEndServerManager` + `BackEndMatchManager` + `SendQueueMgr`(한 GameObject), `Dispatcher`, `DataParser`, `Gamemanager`, `AudioManager`, `KeyController`, `SettingsController`, `GraphicManager`, `ResolutionManager`, `UIManager`, `MenuUI`, `ConnectionUI`, `LoadingManager`, `Login`/`RegisterAccount`/`FindID`/`FindPW` |
| **MainMenuScene** | `MainMenuManager`(+ partial `RoomUI`), `MainMenuScenario`, `UserInfo`, `UserNickname`, `TabUI`, `CharacterSwitcher`, `CharacterDisplayLight`, `CameraSwitch`, `LoadingProgress`, `LoadingProgressManager` |
| **GameScene** | `Gamemanager`, `WorldManager`, `BlockManager`, `MapManager`, `MapInfo`, `InputManager`, `ClientInputManager`, `ItemSystem`, `HitScan`, `BattleSystems`, `RouteMaker`, `ObjectPoolingManager`, `EffectManager`(`Resources/ManagerObjs/EffectManager` 프리팹 인스턴스), `VictoryDecision`, `GameSceneManager`, `ItemIconUI`, `MiinimapUI`, `CameraController`, `LoadResultUI`, `ResultUI`, `MenuUI`, 테스트용 `EffTest`·`efftest2`·`ScreenEffectScaler` |
| 공통 | `SoundPool`, `StyledText` |

- **빌드 씬 어디에도 없는 매니저:** `Clientmanager`, `StyleManager`, `Soundmanager`, `AudioBootStrapper`, `Lightmanager`, `BackendManager`(TestServer에만 있다).
  - 이 중 `Singleton<T>` 파생 클래스에 접근하면 빈 인스턴스가 자동 생성된다.
- **`PlayerController`는 씬에 없다.** `WorldManager.playerPrefeb[]` 프리팹(`Player` 컴포넌트와 함께)을 런타임에 생성한다.
  - 순서는 0 `BasicPlayer`(고양이), 1 `DogPlayer`(강아지), 2 `LizzardPlayer`(악어/도마뱀)이고 메뉴 `CharacterSwitcher`와 저장 값 `character`의 순서와 같다. 1번과 2번은 `BasicPlayer`의 Prefab Variant라서 이동 수치, 콜라이더, 카메라, 이펙트는 `BasicPlayer`를 고치면 함께 바뀐다. 모델, 머티리얼, `Animator`(`BasicMoving`), `Anim_Character`, `ItemPoint`(손뼈 아래)만 캐릭터마다 따로 가진다.
- **메뉴 캐릭터 조명:** `CharacterSwitcher`가 캐릭터를 만들 때 `CharacterDisplayLight.Apply(캐릭터, 순서)`를 부른다. 캐릭터 렌더러를 레이어 3에 두고 `Character Key Light`와 `Character Rim Light`로만 비춘다. 배경 조명 `Directional Light (1)`·`(2)`는 레이어 3을 제외하므로 배경은 영향을 받지 않는다. 바닥 그림자는 레이어 0에 둔 그림자 전용 사본과 `Character Contact Shadow`가 만든다. 캐릭터별 밝기는 `Character Key Light`의 `Looks`(메뉴 캐릭터 순서)에서 조절한다. 머티리얼 에셋은 바꾸지 않고, 게임 씬에는 적용되지 않는다. 캐릭터는 월드 yaw 42°로 놓여 첫 화면(`Virtual Camera (a)`)에서는 뒤쪽 측면으로 보여 눈 끝만 살짝 걸리고, 캐릭터 변경 화면(`Virtual Camera (b)`)에서는 얼굴이 보이며 두 화살표의 가운데(16:9 기준)에 온다. yaw 46~60°에서는 첫 화면에 눈구멍 가장자리만 보이므로 피한다.
- **캐릭터 프로필 이미지:** `06.Image/Character Profiles/*Img (1)`(1·3·5번 플레이어, 상태 창)과 `(2)`(2·4·6번, 좌우 반전). 384×384 투명 배경이고, 팔을 내린 대기 자세를 약 28° 옆에서 찍었다(고개는 기울이지 않고 몸과 같은 앞쪽을 본다). 상체만 나오고, 방향 조명 없이 텍스처 색이 그대로 보이게 평평하게 비췄다. 로딩 화면의 육각형 안쪽 아랫변에 이미지 아래가 맞고, 위쪽 약 13%는 닉네임 자리라 비워 둔다.
- **로딩 화면:** 메인 메뉴에서 게임 씬으로 넘어갈 때 `Gamemanager.LoadSceneAsync`가 `LoadingProgressManager`(`MainMenuScene`의 `Loading UI Canvas`)를 켠다. 아래쪽의 도움말 한 줄은 처음 켤 때 코드로 만들고, 켤 때마다 `tips`에서 하나를 무작위로 고른다.
- `LobbyScene`, `LoadingScene`, `GameResultScene`, `CreditScene`은 빌드 씬이 아니다. 다만 코드에 이 씬 이름 문자열이 남아 있다(`Gamemanager`의 `READY`/`RESULT`/`CREDIT` 상수, `LoadingManager`).
- `Resources/ManagerObjs/*.prefab`과 `InitateLoader`는 현재 아무 코드에서도 로드하지 않는다.

---

## 3. 수명과 싱글톤

| 방식 | 클래스 | 특징 |
|---|---|---|
| `Singleton<T>` (`EssentialScript/Singleton.cs`) | AudioManager, ClientInputManager, EffectManager, UIManager, SettingsController, KeyController, GraphicManager, StyleManager, ItemSystem, HitScan, BattleSystems, DataParser, BackendGameData, UserInfo, MapInfo 등 21개 | `Inst` 접근 시 찾지 못하면 자동 생성한다. 첫 인스턴스는 DDOL이 되고 중복은 파괴된다 |
| 자체 static + DDOL | `Gamemanager`(`Inst`/`GetInstance()`), `BackEndServerManager`, `Clientmanager` | `Gamemanager`는 LoginScene과 GameScene에 모두 배치되어 있으며, 먼저 생성된 쪽이 남는다 |
| 자체 static, DDOL 없음 | `BackEndMatchManager`(`GetInstance()`), `WorldManager`(`Inst`), `BlockManager`(`instance`), `ObjectPoolingManager`(`instance`), `GameSceneManager`, `MainMenuManager` | `BackEndMatchManager`는 `BackEndServerManager`와 같은 GameObject에 있어서 함께 씬을 넘어간다 |
| POCO 지연 생성 | `BackendMapData` | |

**정적 상태(씬을 넘어 유지되며 초기화되지 않는다):**
- `KeySetting.keys`, `EffectSetting.keys`, `SoundSettings.keys`
- `LoadingManager.loadScene`/`loadType`
- `Gamemanager`의 정적 `Action`들(게임 시작과 재접속 시 `delegate{}`로 다시 대입된다)
- `VictoryDecision.OnGameVictory`

---

## 4. 게임 흐름

### 4-1. 로그인 → 메인 메뉴
1. `BackEndServerManager.Start`가 `Backend.Initialize`를 UniTask로 재시도한다. 이후 `Update`에서 `Backend.AsyncPoll()`을 호출한다.
2. `Login.OnClickLogin` → `Backend.BMember.CustomLogin`. 성공하면 `GetUserInfo`와 `BackEndMatchManager.GetMatchList`를 요청한 뒤, 응답을 기다리지 않고 `SceneManager.LoadSceneAsync("MainMenuScene")`를 호출한다.

### 4-2. 매치메이킹
1. `MainMenuManager.Awake` → `IsMatchGameActivate()` → `JoinMatchServer()`. 인터넷 끊김이나 서버 오류로 진행 중인 경기를 확인하지 못하면 메인 메뉴에 있는 동안 5초마다 다시 묻고(`RetryMatchGameActivate`), 매칭 중에는 묻지 않는다(KI-116)
2. `StartMatchmaking` → `CreateMatchRoom` → (200ms 후) `RequestMatch` → `RequestMatchMaking(tab.index)`
3. `OnMatchMakingResponse` 성공 → `ProcessMatchSuccess` → `JoinGameServer` (접속에 실패하면 `MainMenuManager.MatchFailCallback`으로 매칭 화면을 처음 상태로 되돌린다)
4. `OnSessionJoinInServer` → `JoinGameRoom`. 이후 `OnSessionListInServer`/`OnMatchInGameAccess`가 `sessionIdList`와 `gameRecords`를 구성한다.

### 4-3. 게임 준비 → 인게임
1. `OnMatchInGameStart` → `GameSetup` → `OnGameReady`: `SetHostSession()`(SuperGamer가 호스트), `LeaveMatchServer`
2. 호스트가 `Invoke("ReadyToLoadRoom", 0.5f)`로 `LoadRoomScene` 메시지를 보낸다. 모든 클라이언트가 `ChangeState(Ready)`가 된다.
3. 호스트가 `Invoke("SendChangeGameScene", 5f)`로 역할 배정(`RoleAssignMessage`, 6-7)과 `LoadGameScene` 메시지를 차례로 보낸다. → `ChangeState(Start)` → `Gamemanager.ChangeScene("GameScene")`
4. `WorldManager.Start` → `InitializeGame` → `SetPlayerInfo`: 세션마다 `playerPrefeb[modelNum]`을 생성한다. 상대 모델은 아직 모르므로 우선 내 모델(`BackendGameData...character`)로 생성하고(플레이에 필요한 구성이 없는 프리팹이면 `GetPlayableModelNum`이 0번 `BasicPlayer`로 바꾸고, 보내는 모델 번호도 0이 된다), 각 클라이언트는 **자기 세션의** `PlayerModelIdMessage`만 보낸다(생성 직후와 `GameStart` 수신 시 2회). 받은 쪽은 송신자와 세션이 같은지, 모델 번호가 범위 안인지 확인하고, 구성이 없는 프리팹이면 0번으로 바꾼 뒤 상대 캐릭터를 그 모델로 다시 생성해 `players[session]`을 바꾸고(`ReplaceRemotePlayerModel`) 프로필 UI를 갱신한다. 샌드박스 AI의 모델은 호스트가 `AssignAIModels`로 정한다(팀마다 골고루, 같은 조건이면 호스트가 고른 캐릭터를 뒤로 미룬다). AI는 접속한 클라이언트가 없으므로 호스트가 `PlayerModelIdMessage`를 대신 보낸다.
5. 호스트가 `mapId`를 정해 `MapIdMessage`를 보낸다(1~4번 중 무작위. 1~4번은 블록 약 1000개를 흩어 놓은 이전 배치에서 약 30%를 뺀 678~714개짜리이고, 5번은 테스트 맵이다). → `BlockManager.ProcessMapData` → `PlaceBlocks`
6. `GameSceneManager`가 10초가 지나고 이 클라이언트의 맵이 준비되면(`BlockManager.IsMapReady`, 최대 20초 더 기다림) 호스트에서 `StartCount()`를 시작한다. 카운트 화면은 `StartCountUI`가 그린다: 어두운 막 없이 미니맵만 보여 주고, 타이머와 프로필은 숨겼다가 `GameStart`에 서서히 보여 준다. 호스트가 0을 보내고 1초 뒤에 `GameStart`를 보내므로 화면에는 받은 수에 1을 더해 보여 주고, 움직일 수 있게 되는 `GameStart`에 "시작!"을 띄운다. → `GameStart` 메시지 → `ChangeState(InGame)`
7. 호스트의 `GameTimer` 코루틴(600초)이 진행된다. 끝나면 `GameTimeOverMessage`를 보내고, 호스트가 받아 `SendGameEndOrder`를 호출한다. 승리 팀이 없으므로(`VictoryTeam = NotSetting`) 팀전 결과는 무승부다. 이전의 파티클 테두리는 승패와 무승부 모두 꺼 두었다(`VictoryDecision.showBorderEffect`, `LoadResultUI.showBorderEffect`. 켜면 무승부에는 승리 이펙트를 쓴다). 대신 `ResultIntro`가 가장자리 연기(`Resources/ResultIntro/EdgeSmoke` 셰이더, 승리 흰색에 가까운 상아색·패배 하늘색·무승부 금색)를 결과 창 뒤에 깔고, 순위 패널이 나온 뒤에도 옅게 남긴다.

### 4-4. 종료
- 팀 블록이 같은 팀 색의 골대(`VictoryDecision.DecisionTeam`이 같은 트리거: GameScene의 `FinishPoint_Red`/`FinishPoint_Blue`)에 들어가면 그 팀이 이긴다. 판정은 각 클라이언트에서 일어나며(호스트의 판정만 `GameEnd`로 이어진다), 비호스트가 판정 전에 `GameEnd`를 받으면 `VictoryDecision.ApplyRemoteVictory`가 같은 연출을 재생한다. 판정 시 `Gamemanager.IsGameEnd`와 `VictoryTeam`이 설정된다. 이어서 화면의 모든 캐릭터에 팀별로 `WinAction()`(Waving) 또는 `LoseAction()`(Running Tired)을 부르고, `ClientInputManager.SetGameOver`, `OnGameVictory`가 호출된다. 팀은 `PlayerController.myTeam`으로 정한다(`Player.Initialize`가 캐릭터를 만들 때 세션의 매치 팀 정보로 설정한다). 테두리 이펙트를 켤 때 `PlaceUIBehindEffect`가 UI Canvas를 Overlay에서 `Eff Camera`의 Screen Space - Camera로 옮겨 이펙트가 UI 앞에 보인다(지시자 화면은 `Eff Camera`가 스택에 없어 옮기지 않는다). `Eff Camera`는 이펙트가 다른 카메라에 보이지 않도록 맵에서 멀리(z=-5000) 둔다.
- `GameEnd` 메시지는 호스트만 보낸다(`SendGameEndOrder`에서 `IsHost` 확인). 메시지의 `winnerTeam`(호스트가 판정한 `VictoryTeam`)을 받은 쪽이 `VictoryTeam`에 반영한 뒤 결과를 집계한다. → `ChangeState(Over)` → `MatchGameOver`(결과 화면) → 결과 화면에서 ESC(`MenuUI.ESC` → `ClickQuit`, `Over` 상태일 때) → `WorldManager.OnGameEnd` → `MatchEnd`(결과 업로드, 1회만) → `OnMatchResult` → `ChangeState(Result)` → `OnGameResult`(게임 서버 퇴장) + `ChangeScene("MainMenuScene")` 게임 중(`InGame`)에 서버가 먼저 매치를 끝내면(`OnMatchResult`) `ProcessMatchResult` → `WorldManager.EndByServer`가 이 클라이언트에서 결과 화면을 띄우고, 나가기 버튼은 결과를 올리지 않고 바로 나간다(KI-107). 결과 화면이 나오면(`GameSceneManager.ShowResultBase`) 열려 있던 메뉴를 닫고 마우스를 숨기고 잠그며, 캐릭터·카메라·미니맵 키 입력을 받지 않는다. 게임 씬이 끝날 때 마우스를 되돌린다. 순위 패널은 바로 나오지 않는다. `ResultIntro`(`ShowResultBase`가 실행 중에 붙임)가 이긴 팀의 탈출구(1.3초) → 내 캐릭터의 승패 모션과 `ResultTextImg`(WIN/LOSE, 2.5초) → 패널(`Result`)이 올라오는 순서로 보여 준다. 글자는 수행자 화면에서는 캐릭터 머리 위에, 지시자 화면에서는 가운데에 조금 더 크게 나온다. 탈출구에서는 이긴 쪽은 상아색 고리가 퍼지고, 진 쪽은 이긴 팀과 상관없이 하늘색 빛이 화면 밖까지 부풀며 터지고 빛 알갱이가 튄다. 파티클(고리, 빛 알갱이, 별, 색종이, 빛, 비)은 `ResultEffects`가 `Resources/ResultIntro/ResultShape` 셰이더로 만든다. 진 쪽은 해와 주변 빛을 낮추고 내 캐릭터에 스포트라이트를 비춘다(장면이 바뀌면 원래 조명으로 돌아간다). 연출이 시작되면 타이머, 프로필, 미니맵은 `CanvasGroup`으로 숨긴다. 내 카메라를 그대로 옮겨 쓰므로 `CharacterCamera.CameraChange`를 켜고 `CameraCollision`을 끈다. 지시자는 지시자 카메라를 탈출구로 옮기고 탈출구에 빛(이긴 쪽은 상아색 빛살, 진 쪽은 푸른빛과 흘러내리는 점)을 얹으며 맵은 어둡게 하지 않는다(맵 블록 셰이더는 해가 약해지면 얼룩지며 검게 변한다). 무승부는 카메라를 옮기지 않는다. 연출 중 ESC는 패널까지 건너뛰고(`SkipResultIntro`), 그다음 ESC가 나간다. 메시지는 보내지 않으며 각 클라이언트가 자기 화면에서만 재생한다.
- **상대 팀 전원 이탈:** 게임 중에 상대 팀 사람(AI 제외)이 모두 접속이 끊긴 채 10초(`OPPONENT_LEAVE_TIME`)가 지나면 호스트가 자기 팀을 `VictoryTeam`으로 정해 `GameEnd`를 보낸다(`WorldManager.CheckOpponentLeave`). 10초 안에 한 명이라도 돌아오면 다시 센다. 호스트가 나간 경우에는 새 호스트가 센다.
- 결과 업로드가 실패해도 `OnMatchResult`에서 `Result` 상태로 바꿔 메인 메뉴로 돌아간다(`Match_InGame_Timeout` 제외). 응답 전에 인게임 서버 연결이 끊기면 `OnLeaveInGameServer` → `ProcessDisconnectOnUpload`가, 나가기 전에 이미 끊겼으면 `MatchEnd`가 `Result`로 바꾼다(KI-112). 게임 중 메뉴의 나가기는 결과를 올리지 않고 바로 `Result`로 바꿔 메인 메뉴로 간다(KI-115). 이때 `IsDesertion`이면(내가 접속해 있고, 나간 팀원을 끝까지 기다린 적이 없거나 지금 기다리는 중. 상대 팀이 나갔는지는 상관없다) 확인 창에 탈주 경고를 띄우고, 나가면 `StartMatchPenalty`가 3분(`MATCH_PENALTY_TIME`) 매칭 제한을 계정별로 `PlayerPrefs`에 저장한다. 메인 메뉴는 그동안 플레이 버튼을 끄고 남은 시간을 보여 주며, 하던 경기로의 재접속은 막지 않는다. 이 컴퓨터에만 저장하므로 다른 컴퓨터에는 적용되지 않고, 게임을 강제로 끈 경우에는 제한이 걸리지 않는다. 게임 중 내 연결이 끊기면 `OnLeaveInGameServer` → `ProcessDisconnectInGame`이 안내판을 3초(`DISCONNECT_NOTICE_TIME`) 보여 주고 `Result`로 바꾼다.

### 4-5. GameState
`Login, MatchLobby, Ready, Start, InGame, Over, Result, Reconnect` (`Gamemanager.cs`). 상태 전환은 `Gamemanager.ChangeState`로 한다.

---

## 5. 네트워크

### 5-1. 송신과 수신
- **송신:** `BackEndMatchManager.SendDataToInGame<T>(msg)` → `DataParser.DataToJsonData`(JsonUtility + UTF-8) → `Backend.Match.SendDataToInGameRoom` (싱글 테스트에서는 로컬 수신 경로로 되돌린다, 8장). 인게임 서버에 연결되어 있지 않으면(`isConnectInGameServer`) 보내지 않는다
- **에코:** 서버는 보낸 클라이언트를 포함해 모든 클라이언트에게 메시지를 다시 보낸다.
- **수신:** `OnMatchRelay`(`BackEndMatchManager.cs`)가 다음 순서로 넘긴다.
  1. `PrevGameMessage`(`BackEndInGame.cs`): `AIPlayerInfo`, `LoadRoomScene`, `LoadGameScene`, `RoleAssign`(송신자 세션도 받는다)
  2. `WorldManager.Inst.OnRecieve`
  3. `BlockManager.instance.OnRecieve`
- **폴링:**
  - `Backend.Match.Poll()`은 `Update`와 10ms `PollingCoroutine` 두 곳에서 호출된다.
  - 호스트의 로컬 큐도 두 곳에서 처리된다.
  - `SendQueue.Poll()`은 `SendQueueMgr`가 처리한다.

### 5-2. 메시지 체계 (두 가지가 공존한다)
| 체계 | 위치 | 판별 | 예 |
|---|---|---|---|
| `Protocol` | `Server/BackEnd/Protocol.cs` (namespace `Protocol`) | `Message.type`(`Protocol.Type` enum) | `KeyMessage`, `GameStartMessage`, `GameTimerMessage`, `MapIdMessage`, `ItemReady`, `GetItem`, `ItemDrop`, `ImmediateUseItem`, `RunEffect`, `PlayerDownedMessage`, `HammerImpactMessage`, `RoleAssignMessage`, `BlockOrderMessage`, `PlayerHpMessage`, `PlayerGrabMessage`, `LoadRoomScene`, `BlockMoveMessage`, `BlockNoMove` |
| `DataScripts` | `DataScripts.cs` (namespace `DataScripts`) | `BasicData`의 `DataTypes` | `C_MovementData`, `ItemData`, `BlockData`(송신하는 곳 없음) |

`WorldManager.OnRecieve`는 모든 메시지를 두 형식으로 한 번씩, 총 두 번 역직렬화하고 각각 `switch`로 처리한다.
같은 `type` 숫자가 두 enum에서 다른 의미를 가진다. 예: `DataTypes.BlockData`(3)는 `Protocol.Type.PlayerAttack`(3)으로도 처리된다. 그래서 블록 이동은 `Protocol.BlockMoveMessage`로 보낸다.

### 5-3. 권한
| 주체 | 담당 |
|---|---|
| 호스트(SuperGamer) | 시작 카운트, 게임 타이머, 맵 ID, 지시자 역할 배정, 동기화 메시지, AI 플레이어 설정, 샌드박스 AI 캐릭터의 이동·체력·쓰러짐(AI 세션으로 대신 보낸다, 6-8) |
| 각 클라이언트 | 자기 캐릭터 이동(`C_MovementData`), 아이템 획득과 사용. 수신 측은 보낸 사람이 자신이면 무시한다 |
| 원격 캐릭터 | 수신한 `curNetPos`로 Lerp 이동한다 |
| 블록 | 블록을 잡거나 밀거나 휘핑기 바람으로 민 클라이언트가 위치를 결정한다. `BlockObject.BlockMove`가 이동 중 0.05초 간격(`blockSendInterval`, 플레이어 상태 전송 간격과 같음)으로 `BlockMoveMessage`(blockId는 맵의 `blockNum`, int)를, 멈추거나 놓을 때 `BlockNoMove`를 보낸다. 수신 측은 `WorldManager.ProcessBlockPosition` → `BlockManager.GetBlockDict()`로 블록을 찾아 Lerp로 따라가고, `BlockNoMove`는 그 위치로 맞춘다. 자기 메시지와 없는 blockId는 무시한다 |

### 5-4. 비어 있는 계층
`NetworkIOSystem/`의 `NetworkIOmanager`, `NetworkInputReciver`, `NetworkOutputSender`는 빈 스텁이다. 참조하는 코드나 씬이 없다. 같은 폴더의 `DataParser`만 실제로 사용된다. (`Server/Commander.cs`는 지시자 역할 구현으로 채워졌다, 6-7)

---

## 6. 게임플레이 시스템

### 6-1. 캐릭터 (`CharacterControllSystem/`)
- 상속 구조: `CharacterProperty`(HP/SP/Shield, `UnityEvent<float>`) → `MovementController`(빈 가상 메서드) → `PlayerController`(약 1,700줄)
- `PlayerController`는 `IHitScanTarget`, `IHitScanner`, `IObjectId`를 구현하며 다음을 모두 담당한다: 상태 머신, 이동, 점프, 아이템, 상태이상(슬로우, 넉백, 도트, 바인드), 잡기, 승패 처리, 네트워크 송신.
- **상태 머신:** `StateMachine` + 추상 `BaseState`(POCO)
  - 상태: `Character_Create/Idle/Move/Jump/Down/Recovery/ItemUse`, `Characater_ItemReady`. `Character_GameEnd` 클래스는 있지만 등록되지 않았다.
  - 쓰러짐: `DownAction()` → `Character_Down`(`downTime`, 기본 2초) → `Character_Recovery`(`wakeUpTime`, 기본 0.5초) → `MoveStateCheck`로 Idle/Move. 쓰러질 때 잡고 있던 블록을 놓고(`DeGrab`), 두 상태 동안 `LockActions`로 이동·점프·아이템 준비/사용을 막으며 잡기도 하지 않는다. 방어막이 깨질 때(`GetDamaged`에서 방어량 0 → `ShieldCrashed`)와 체력이 0이 될 때(`KnockOut`) 쓰러진다. 체력 0으로 쓰러지면 일어날 때 체력을 가득 채운다(`RecoverFromKnockOut`). 아이템 효과는 맞은 본인의 클라이언트에서만 적용되므로 쓰러짐도 본인 클라이언트에서만 생기고, `DownAction`이 본인 캐릭터일 때 `PlayerDownedMessage`(`Protocol.Type.PlayerDowned`, 이전에 정의만 있고 쓰이지 않던 값)를 보낸다. 다른 클라이언트는 `WorldManager.ProcessPlayerData(PlayerDownedMessage)` → `ExecuteDownAction()`으로 같은 쓰러짐을 재생한다. 메시지의 위치는 원격 캐릭터의 목표 위치(`curNetPos`)로 넣고 이동 입력(`curNetAxis`)은 0으로 둔다. 애니메이션은 Movement Layer의 `Stun`(`Rifle Hit To Back`, 뒤로 넘어져 누움, `PlayDownMotion`)과 `WakeUp`(`Hit On Legs`의 60% 지점부터 1.4배속, `PlayWakeUpMotion`)이며, `WakeUp`은 끝나면 Animator 전이로 Idle에 돌아간다. 바나나 미끄러짐(`Slide`→`WakeUp` 전이, Offset 0.6)도 같은 일어나기를 쓴다.
  - 등록 위치는 `PlayerController.Start`의 `p_States[pState]`다. 상태마다 `Dictionary<pFunc, ableFunc>`로 허용 동작을 정한다.
  - 전환은 `PlayerController` 메서드와 `OnCollisionEnter`(착지)에서 `PlayerSM.ChangeState`로 한다.
  - `Update`에서 `LogicUpdate`를 호출한다. `PhysicsUpdate` 호출은 주석 처리되어 있다.
- **이동:** `transform.position`을 직접 바꾼다. Rigidbody는 점프 `AddForce`에만 쓴다.
- **점프:** `Jump()`(Space)가 `Character_Jump`로 바꾸고 `CharacterJump`가 `AddForce`와 함께 Movement Layer의 `Jump` 상태(`Jump.anim`, 2.17초)를 도약 지점 0.7초부터 재생하며 `IsJump`를 켠다(켜져 있는 동안 `Jump → Landing` 전이가 일어나지 않는다). 착지는 `OnCollisionEnter`에서 ground 레이어이거나 위를 향한 접촉면(블록·다른 캐릭터 윗면)이면 `JumpEnd`로 처리하고, 이동 입력에 맞는 Idle/Walking/Running으로 바로 섞어 돌아간다(`Landing` 상태는 모션이 없어 쓰지 않는다). 아이템 사용 중·쓰러짐·일어남 중에는 뛰지 않고, 아이템 준비 중에 뛰면 E와 같은 준비 해제(`ItemReady()`, 다른 클라이언트에도 알림)를 먼저 한다. 공중에서 쓰러지면 점프를 끝낸 것으로 친다. 점프 모션은 본인 화면에서만 재생되고 다른 클라이언트는 위치 동기화만 받는다.
- **손에 든 아이템:** `ItemSystem.GiveItem`이 풀에서 `ItemPoint`(오른손 뼈 아래) 자식으로 꺼내고, 준비할 때 `Items.Initate`가 손에 붙어 있는 동안 위치와 회전을 `ItemPoint` 기준 `holdPosition`/`holdEuler`(아이템 프리팹의 `Items` 필드, 기본 0)로 맞춘다. 루트의 +Y는 손가락 방향이라 병은 거꾸로 들리므로 드링크와 폭탄은 이 값으로 바로 세우고, 망치와 두루마리도 이 값으로 세워 든다. 들고 다니는 동안(상체 모션, 쓰러짐, 결과 모션이 아닐 때)에는 `PlayerController.UpdateItemCarry`가 오른손을 몸 옆의 정해진 자리(`carryPoint`)로 옮기고(`PushPose.CarryRight`), `Items.UpdateHeldPose`가 아이템을 그 자리에 맞춘다(`carryEuler`/`carryOffset`). 아이템이 몸과 겹치면 겹친 만큼 캐릭터의 오른쪽으로 비킨다(`bodyClearRadius`/`bodyClearCenter`와 캐릭터의 높이별 반지름, 머리 크기는 캐릭터 프리팹의 `headRadius`). 던지기 같은 동작 중에도 비킨다. 폭탄 3종은 몸통만큼 커서 비키고 나면 손과 떨어지므로, 손을 겉면에 얹는다(`gripDirection`, `Items.TryGetGripPoint`). 아이템의 크기나 모양을 바꾸면 이 값들도 맞춰야 한다. CurseScroll의 이펙트(`curseEffect`)는 사용할 때만 켜고 똑바로 세운다. 마시는 동작(`HoldDrinkItem`)이 루트 +Y를 병 입구로 쓰므로 모델 자식의 각도는 바꾸지 않는다. Bomb은 중력 없는 Rigidbody라 손에 든 동안 Kinematic으로 두고 던질 때(`SetParent(null)` 직후) 되돌린다.
- **밀기와 달리기:** 미는 모션은 `Walking` 상태에만 있어, 달리며 밀 때도 모션은 `Walking`(`IsRunning` false)이고 발먼지는 달리기를 따른다(`UpdateMoveAnimation`). 블록을 옮기는 속도(밀기, 잡고 밀고 당기기)는 걷는 속도의 0.6배(`walkPushRate`), 달리면 0.8배(`runPushRate`)다. 힘을 주기 시작하면 0.15초 버틴 뒤 0.5초에 걸쳐 제 속도가 되고, 방향을 바꾸거나 0.15초 넘게 쉬면 처음부터 다시 버틴다(`GetPushScale`).
- **상체 애니메이션:** `BasicMoving.controller`의 `UpperBody Layer`(Movement 다음, Override, 마스크 `UpperBody.mask`: `mixamorig:Spine` 아래만)를 `PlayerController.UpdateUpperBodyLayer`가 매 프레임 조절한다. 블록 면에 닿아 미는 중이면 가중치 0이고 `PushBlend`로 Walking 블렌드 트리의 앞 자리를 `Standing Walk Forward`(팔을 앞으로 뻗은 걷기)로 바꾼다. 밀지 않을 때 `MoveAxisX` 성분이 있으면(옆 클립은 팔을 든 자세) 걷기·달리기 모두 상체 `Idle`(`Happy Idle`, 팔 내림)로 덮고, 앞·뒤 이동이면 덮지 않으며, `Walking`/`Running`에서 멈춰 중앙 `Standing Idle`만 재생될 때는 덮는다(덮기 0.04초, 풀기 0.15초). 원격 캐릭터는 밀기 여부를 받지 않으므로 이동 방향 바로 앞에 블록이 닿아 있는지로 판단한다. 마스크 경로는 Animator가 붙은 모델(`cat_V2`) 기준이다. 잡고(우클릭, `KeyAction.Grab`) 앞으로 밀 때도 같은 미는 자세를 쓰고, 당길 때는 쓰지 않는다. 다 마신 음료는 `EndDrinkHold`가 모델만 숨기고(`Items.SetModelVisible`), 아이템 칸은 효과가 끝날 때까지 차지한다. 두루마리 2종도 주문 모션이 끝나면 모델만 숨긴다(`Items.HideModelAfterMotion`). 붙어 있는 파티클은 숨기지 않고, 숨긴 동안은 빈손 자세를 쓴다.
- **미는 자세:** 블록을 미는 동안 `PushPose`(`PlayerController`가 만드는 일반 클래스, 컴포넌트 아님)가 `LateUpdate`에서 뼈만 돌린다. 미는 면을 향해 골반이 1/6, 허리 세 마디가 5/6을 나눠 돌고(옆으로 밀면 약 15°+75°, 정면이면 0°), 두 손을 어깨 앞의 블록 면에 붙인다. 0.15초에 걸쳐 들어가고 풀린다. 면의 위치는 충돌 상자에 그림이 튀어나온 길이(최대 0.05)를 더해 정하고, 손끝이 면을 넘으면 손을 되돌려 블록을 뚫지 않게 한다. 밀지 않을 때도 옆면 0.4 이내면 손이 뚫는 것만 막는다. 얼굴이 블록에 묻히는 만큼 몸(그림만)을 뒤로 물린다. 오른손에 아이템이 있으면 왼손만 붙이고, 마시기·던지기 같은 상체 모션 중에는 쓰지 않는다. 캐릭터 방향, 카메라, 충돌, 이동, 네트워크 메시지는 바뀌지 않으며 원격 캐릭터도 각 화면에서 같은 방법으로 계산한다. 블록을 잡고 있는 동안에는 멈춰 있거나 당길 때도 같은 자세를 쓴다. 원격 캐릭터는 잡기 여부를 받지 않으므로, 이동 방향 반대쪽에 붙은 블록이 같은 쪽으로 따라오면(`BlockObject.IsNetMovingAlong`) 당기는 것으로 본다. 캐릭터를 잡는 동안에도 같은 방법으로 상대에게 두 손을 뻗는다.
- **마시기:** `PlayerController.PlayDrink()`(GuardDrink, PowerDrink, StaminaDrink가 호출)가 `UpperBody Layer`의 `Drink` 상태(`FIxedClips/Drinking.anim`)를 가중치 1로 재생해 상체만 마시고 하체는 Movement Layer의 Idle/걷기를 따른다. 클립이 끝나면 상체를 `Idle`로 되돌리고 위 일반 처리로 돌아간다. 마시는 동안은 달리기 키를 눌러도 걷는다(`IsRunActive`, 스태미나도 줄지 않음). 클립은 왼손으로 마시는데 아이템은 오른손 `ItemPoint`에 붙어 있고 머리가 커서 손이 입에 닿지 않으므로, 마시는 동안 `LateUpdate`에서 병 입구(+Y)를 입(`drinkMouthOffset`, 머리 뼈 기준)에 맞추고 몸통을 얼굴 앞에서 조금 위(`drinkBottleDir`)로 두며, 클립 중간에 고개를 숙여도 병 몸통이 수평에서 `drinkMinRaiseAngle`(30도) 아래로 내려가지 않게 한다. 클립 처음·끝(`drinkMoveRange`)에는 원래 자리와 섞고, 끝나면 원래 자리로 돌린다. Movement Layer의 전신 `Drink`(트리거 `Drinking`)는 상체 레이어에 `Drink`가 없는 Animator에서만 쓴다.
- **아이템 사용 모션:** 비슷한 아이템끼리 같은 상체 모션을 쓴다. `Items.ItemUse()`가 `PlayUseMotion()`(가상 메서드)을 부르고, 던지는 아이템(Bomb, BananaTrap, SpiderBomb, InkBomb)은 `PlayThrow()`(`UpperBody Layer`의 `Throw`, `Goalie Throw`를 40% 지점부터), 두루마리(BlockChangeScroll, CurseScroll)는 `PlayCast()`(`Cast`, `Standing 2H Cast Spell 01`), 총 모양 아이템(WhippingMachine, MinimalRazer)은 `PlayShoot()`(`Shoot`)로 재정의한다. 총 모양 아이템은 들고 있는 동안 `aimForward`로 플레이어 앞을 향한다. 마시기와 같은 상체 모션 처리(`PlayUpperAction`)를 쓰며, 던지기·주문은 클립의 80%에서 끝낸다. ToyHammer는 `PlaySmash()`(`Smash`, `Standing 2H Magic Area Attack 02`를 2배속으로 25% 지점부터, 내리찍은 직후인 50%에서 끝냄)로 망치를 뒤로 들었다 앞 바닥을 내리찍으며, 내리찍는 순간(`PlayerController.SmashImpactDelay`, 0.33초)까지 망치를 손에 든 채 기다렸다가 판정하고 반납한다. 휘두르는 동안 망치는 손의 위치만 따라가고, 각도는 `Item_ToyHammer.LateUpdate`가 캐릭터 정면 기준으로 정한다(머리 위로 들었다가 앞으로 내리찍음). 타격 여부는 휘두른 플레이어 본인의 클라이언트가 정한다: 내리찍는 순간 쓰러지지 않았으면(`IsDown`) `HammerImpactMessage`(`Protocol.Type.HammerImpact`)를 보내고, 다른 클라이언트의 망치는 이 확인을 받았을 때만(`Item_ToyHammer.ConfirmImpact`) 타격 판정을 한다. 확인 전에 휘두른 플레이어가 쓰러지거나 2초 안에 확인이 오지 않으면 타격하지 않는다. 피해와 기절은 지금처럼 맞은 플레이어 본인의 클라이언트에서 적용된다. 싱글 테스트 더미(F4)는 확인을 보낼 클라이언트가 없으므로 `SingleTestDummy`가 같은 시점에 `ConfirmImpact`를 대신 부른다. 아이템 사용은 원격 클라이언트에서도 `ItemUse()`로 재생되므로 모션도 같이 보인다.
- **이동 애니메이션 전환:** `UpdateMoveAnimation`이 정지에서 출발할 때는 `MoveAxisX/Y`를 바로 설정하고, 이동 중 방향 전환에는 `RotateMoveAxis`로 방향을 초당 900°로 회전시키고 크기는 약 0.08초에 걸쳐 맞춘다(반대 방향 전환이 블렌드 트리 중앙 `Standing Idle`을 지나지 않게, 좌우 반전은 앞을 거쳐, 앞뒤 반전은 옆을 거쳐 돈다). 블록을 잡고 밀고 당길 때는 Damp 0.08초로 따라간다. `MoveMotionStop`은 `MoveAxisX/Y`를 마지막 방향으로 남겨 정지 전환이 블렌드 트리 중앙(`Standing Idle`)을 거치지 않게 하고, 마지막 이동 후 0.1초 안의 정지 요청은 무시한다(방향키를 바꾸는 사이의 빈 프레임). Movement 레이어의 `Walking`/`Running`→`Idle` 전환은 Exit Time이 없고(0.25초), `Idle`→`Walking`/`Running` 전환은 0.15초이며, `Idle`/`Walking`/`Running` 사이 전환은 Interruption Source가 `Current State Then Next State`다. `Idle`의 전환은 `Idle→Running`이 `Idle→Walking`보다 먼저 평가되어, 정지 상태에서 방향키와 Shift를 함께 누르면 걷기를 거치지 않고 바로 달린다. 이동 중 Shift로 걷기와 달리기를 바꾸면 `CrossFadeRunKeepingPhase`가 다음 상태를 지금 걸음의 정규화 시간에서 시작하게 직접 전환한다(옆·뒤는 같은 클립이라 0.08초, 앞으로 갈수록 0.25초).
- **소유 판정:** `Gamemanager.Inst.currentPlayer`와 비교한다(`isOwner`, `isPlayersConrtol`). `currentPlayer`는 `WorldManager.SetPlayerInfo`와 `Player.Initialize`(isMe)에서 생성한 내 캐릭터의 `GetComponent<PlayerController>()`로 지정한다. 에디터에서는 `Gamemanager.Start`도 `FindObjectOfType`으로 임시 지정한다.

### 6-2. 입력 (`EssentialScript/ClientInputSystem/`)
- `ClientInputManager`(`Singleton`)가 레거시 `Input`으로 `KeySetting.keys[KeyAction]`을 매 프레임 확인하고, `Gamemanager.Inst.currentPlayer`의 `AxisX`/`AxisY`와 행동 메서드를 호출한다. 내 캐릭터가 없으면 아무것도 하지 않고, 승패가 정해진 뒤(`IsPlayEnded`)에는 이동 축을 0으로 두고 새 동작을 시작하지 않는다(키를 떼는 처리와 시점 회전은 계속한다). 이동 축은 `UpdateMoveAxis`가 매 프레임 현재 눌린 방향키로 다시 계산한다(같은 축의 두 키가 함께 눌리면 나중에 누른 키, 키 반전이면 부호 반전).
- `KeySetting`(`KeyInputMapper.cs`)은 static 클래스로 기본 키를 가지고 있다. 키 변경은 `KeyController`(LoginScene)가 PlayerPrefs `KeyBinding_{action}`에 저장한다. 불러올 때 한 키가 두 동작에 걸려 있으면 `KeySetting.ResolveDuplicateKeys`가 기본 키가 아닌 쪽을 기본 키로 되돌려 다시 저장한다.
- 별도로 `Server/BackEnd/InputManager`가 WASD를 `KeyMessage`로 송신한다. 호스트는 로컬 큐에 넣는다.
- ESC는 `SettingsController`, `KeyController`, `ResultUI`가 각각 따로 처리한다. GameScene에서는 `SettingsController`가 `MenuUI.ESC`를 불러 메뉴를 열고 닫으며, 이때는 설정에서 바꾼 메뉴 키(`KeyAction.Menu`)도 ESC와 똑같이 받는다. 키 입력 대기나 중복 확인을 취소하는 ESC와 방금 지정한 키(`KeyController.IsUsingEsc`)에는 창을 닫지 않는다.
- 게임 중 메뉴(메뉴에서 연 설정 창 포함)가 열려 있으면 `MenuUI.IsOpen`이 참이고, 캐릭터 조작, 카메라 회전과 확대, 지시자 카메라 이동과 블록 지시 입력을 받지 않는다. 누르고 있던 키를 떼는 것은 처리한다. 게임과 다른 플레이어는 멈추지 않는다.

### 6-3. 아이템 (`ItemSystem/`)
- `Items`(현재 사용하는 베이스)를 `Item_*` 12종이 상속한다. `ItemProperty`가 `Value1~5`, `ItemCode`, `EffectCode`, `SoundCode`를 가진다.
- `ItemSystem`(`Singleton`)이 Inspector 리스트로 `ItemKeys[ItemCode]`를 구성한다. `GiveItem`은 `ObjectPoolingManager.GetObject<Items>(prefab.name)`으로 생성한다.
- 획득: 인게임(`GameState.InGame`) 중 아이템이 없는 본인 캐릭터는 `itemGiveInterval`(기본 10초)마다 `PlayerController.AutoGiveItem` → `GetItem()`으로 `ItemBase`에서 무작위 아이템을 받고, `GetItem` 메시지로 다른 클라이언트에 알린다. 던지는 아이템(Bomb, BananaTrap, InkBomb, SpiderBomb)은 착지하면 `Items.ReleaseSlot()`으로 아이템 칸을 비우므로, 설치된 폭탄·바나나가 남아 있어도 착지한 때부터 다음 아이템 시간을 센다. 테스트용 Q키(`KeyAction.ItemCreate`)도 같은 `GetItem()`을 호출한다.
- 버리기: 버리기 키(`KeyAction.Discard`, 기본 R)는 `PlayerController.DiscardItem()`으로 쓰지 않은 아이템을 풀로 돌려보내고 `ItemDrop` 메시지로 알린다. 버린 아이템은 바닥에 남지 않고 바로 사라지며, 그때부터 다음 자동 지급 시간을 센다. 사용 중이거나 효과가 남은 아이템은 버릴 수 없고, 기절·쓰러짐·일어남 중에도 버릴 수 없다. 받은 쪽은 `ExecuteDiscardItem()`을 실행한다.
- 아이템 메시지 수신: `WorldManager.OnRecieve`의 `GetItem`, `ItemReady`, `ItemDrop`, `ImmediateUseItem`, `PlayerDowned`, `HammerImpact`, `PlayerHp` case는 메시지의 `playerSession`이 송신자(`args.From.SessionId`)와 다르면 무시하고, 처리 함수가 `TryGetSenderController`로 내 세션의 메시지와 모르는 세션을 무시한다. 이동 동기화(`PlayerBasicData`/`C_MovementData`)도 같은 방식으로 송신자와 세션을 확인한다. `PlayerAttack`, `PlayerNoMove`는 호스트가 다른 플레이어 대신 보내는 구조여서 송신자 일치는 확인하지 않고 `GetPlayer`로 세션 존재만 확인한다(현재 두 메시지를 보내는 코드는 없다). `Key` 수신(`ProcessKeyEvent`)은 지금 아무 처리도 하지 않는다.
- 효과 적용: `PlayerController.Hit`(`IHitScanTarget`)가 `item.myCode`로 `switch`해 `GetComponent<Item_X>().ValueN`을 읽는다. 아이템 효과는 맞은 플레이어 본인의 클라이언트(`Gamemanager.Inst.currentPlayer == this`)에서만 적용한다.
- 피격 모션(`UpperBody Layer`): 폭탄·뿅망치는 `PlayHit()`(`HitHeavy`, `Rifle Hit To Back`의 앞 42%), 먹물은 `PlayLightHit()`(`Hit`, `Standing React Small From Right`)를 재생한다. 기절해 있는 동안은 피격 모션이 끝나면 `Dizzy`(`Running Tired` 30% 지점부터 반복)로 비틀거린다. 바나나는 기본 레이어의 `Slide`(`Hit On Legs`)로 넘어진다. 다시 맞으면 처음부터 재생하고, 쓰러짐·승패 모션 중에는 재생하지 않는다. 다른 플레이어의 캐릭터에는 체력과 상태를 바꾸지 않고 모션, 별, 소리만 보여 준다(`Hit`의 앞부분, `ShowRemoteStun`, `ShowRemoteSlip`). 승패가 정해진 뒤(`IsGameEnd`)에는 맞지 않는다.
- 총 모양 아이템: 벽과 블록에 막힌다(`Items.ScanEnemiesAhead`). WhippingMachine은 1초 동안 앞쪽 4 거리 안의 캐릭터를 팀 구분 없이 밀어내고(피해 없음), 가려지지 않은 블록을 면의 축으로 초당 0.5씩 민다(`Items.PushBlocksAhead`). 블록은 쓴 사람의 클라이언트만 옮기고 걸어서 밀 때와 같은 `PushMove`로 위치를 보낸다. 쓰는 사람도 자기 클라이언트에서 반동으로 초당 0.25씩 뒤로 밀리고, 벽·블록·캐릭터 앞에서 멈춘다(`PlayerController.Recoil`). MinimalRazer는 상대 팀만 맞고, 맞은 상대의 크기와 속도를 5초 동안 절반으로 줄인다(`PlayerController.GetShrink`). 맞은 본인의 클라이언트에서만 적용되고 다른 화면에는 모습만 보인다.
- 스태미나: 달리면 초당 15(`SPConsumption`) 줄고 달리지 않으면 초당 10(`SPRecovery`) 찬다(최대 100). 0이 되면 `exhaustTime`(3초) 동안 탈진해 걷는 속도가 0.6배가 되고, 달리기·블록 잡기·아이템 준비와 사용이 막힌다. StaminaDrink는 탈진 중에도 쓸 수 있고, 탈진을 끝내고 5초에 걸쳐 100을 채운다. 본인 클라이언트에서만 계산하며(`StaminaWork`) 다른 클라이언트에 알리지 않는다.
- **캐릭터 잡기:** 잡기 키(기본 우클릭)를 누르고 있으면 앞의 캐릭터를 팀 구분 없이 잡아 끌어온다(`PlayerController`의 `캐릭터 잡기` 영역). 잡을 수 있는 블록이 있으면 블록이 먼저다. 정면 45° 안(옆 블록도 없으면 110° 안), 몸 사이 0.5 이내, 사이에 벽·블록이 없을 때 잡힌다. 최대 1.5초이고, 잡은 쪽은 속도 0.6배에 달릴 때만큼 스태미나가 줄고, 잡힌 쪽은 속도 0.4배로 끌려간다. 둘 다 달리지 못한다. 잡기 키를 떼거나, 잡힌 쪽이 점프 키를 5번 누르거나, 잡은 쪽이 맞거나 기절하거나 아이템을 쓰거나 돌아서거나 탈진하거나, 둘 중 하나가 밀려나거나 미끄러지거나 쓰러지면 풀린다. 풀린 캐릭터는 3초 동안 누구에게도 다시 잡히지 않는다. AI는 잡지 않지만 잡힐 수는 있다.
  - 네트워크: 잡은 쪽이 `PlayerGrabMessage`(`isGrab` true)를 보내고, 놓을 때는 잡은 쪽이나 잡힌 쪽이 false를 보낸다. 끌려가는 움직임은 잡힌 쪽의 클라이언트가 계산해 이동 동기화로 알린다. 잡힌 쪽은 잡힐 수 없는 상태(3초 보호, 쓰러짐, 이미 잡힘, 서로 잡음)면 놓으라고 답한다. 놓기 메시지가 오지 않으면 0.5초 뒤 스스로 푼다.
- 밀려남·미끄러짐(`PushOut`, `CharacterSlide`)은 `LimitForcedMove`로 벽·블록 앞에서 멈추고, 시작할 때 잡고 있던 블록을 놓는다.
- 폭탄(`Item_Bomb`): 착지하면 던진 방향으로 0.35초 동안 최대 0.5만큼 구르고(`Items.RollOnGround`, 벽이나 블록에 닿으면 멈춤) 바로 터진다. 반경 `Value3`(3) 안의 캐릭터에게 팀 구분 없이 `Hit`을 호출한다(던진 사람 제외). 상대는 피해를 입고 밀려나고, 같은 팀은 피해 없이 밀려나기만 한다(`Items.IsUsedByTeamOf`). 블록은 밀지 않는다. `Value2`는 쓰지 않는다. 먹물 폭탄과 거미줄 폭탄도 같은 방법으로 구른 뒤 터진다. 던지는 아이템은 착지하면 `Items.SnapToGround()`로 바닥에 내려놓는다.
- 명중 검사: 아이템이 `Items.ScanHitTarget(range)`를 호출한다. `HitScan`으로 찾은 플레이어 중 사용자 본인과 같은 팀을 빼고, 적 팀 첫 대상에 대해 `IHitScanner.AddTarget`/`Hit`를 호출한다. 현재 Bomb, BananaTrap, ToyHammer, InkBomb이 사용한다.
- 뿅망치(`Item_ToyHammer`): F로 사용하면 캐릭터 앞쪽 `Value5` 거리 지점에서 반경 `Value3`을 스캔해 첫 적에게 `Hit`을 호출하고 바로 반납된다. 맞은 쪽은 `Value1` 피해와 `Value2`초 기절을 받는다. GameScene `ItemBase`의 값은 피해 20, 기절 2, 반경 1, 거리 1.5다(임시값). 상대 클라이언트에서는 `ImmediateUseItem` 수신 → `ExecuteItemUse`로 같이 실행된다.
- 소인화 연출(`PlayerController.Shrink`): 3단계(`shrinkSteps`)로 나눠 줄고 단계마다 `Resources/EffectPrefabs/ShrinkHit`를 터뜨리며 몸이 젤리처럼 울린다(`WobbleModel`). 울림은 카메라와 충돌체가 흔들리지 않도록 모델(`myAnim`)의 크기만 바꾼다. 작아진 동안 `ShrinkStatus`(원과 아래 화살표)가 캐릭터를 따라다닌다. 원래 크기로는 한 번에 돌아온다. 두 이펙트는 `EF/Prefeb/EF_Skill_1_Hit`, `EF_Skill_1_Enemy`의 크기와 움직임을 고친 복사본이다(색은 원본 그대로). 이동 속도는 맞은 순간부터 절반이다.
- 휘핑기(`Item_WhippingMachine`)의 바람 이펙트: 정면이 벽이나 블록으로 막히면 `LateUpdate`에서 면을 넘은 바람 파티클을 지우고, 그 면에 `Resources/EffectPrefabs/WindSplash`를 띄워 퍼지게 한다. 보이기만 하고 밀기 판정과는 관계없다. 막혔는지는 정면 가운데 한 줄로만 본다.
- 먹물 폭탄(`Item_InkBomb`): 폭탄과 같은 아치 경로로 날아가 바닥에 닿으면 구르지 않고 바로 터지며(다른 폭탄 2종은 조금 구른다), 그 자리에서 반경 `Value3`을 한 번 스캔하고 반납된다. 맞은 쪽은 `GetCrowdControl(Blind, Value2, Value1)` → `PlayerController.GetBlind`로 `Value2`초 동안 화면이 가려진다(사용자 본인 캐릭터만). 가림 UI는 GameScene `UI Canvas/BlindOverlay`(`BlindOverlayUI`, 큰 얼룩 3개 위에 작은 얼룩을 화면 칸마다 하나씩(그림 4종) 튀기고, `Value1`은 얼룩 뒤를 어둡게 하는 정도. 얼룩 그림은 `Resources/Ink`)이고, 플레이어 프리팹이 씬 오브젝트를 연결할 수 없어 `BlindOverlayUI.Inst` 정적 참조로 찾는다. GameScene 값은 가림 0.9, 지속 3, 반경 2, 속도 2, 사거리 5다(임시값). 맞은 캐릭터의 몸에는 모든 클라이언트에서 `Value2`초 동안 얼룩이 묻는다(`CharacterInk`가 `Resources/InkStain` 재질을 덧씌웠다 뺀다). 묻어 있는 동안 움직이면 거리마다 발자국(`Resources/Ink/InkFootprint`)을 찍는다. 각 화면이 캐릭터의 움직임을 보고 따로 찍으며 메시지는 없고, 밟아도 효과가 없다. 바닥 얼룩은 `E_InkBomb`의 `Splat`(`VFX_InkFloor`)이다.
- 저주 두루마리(`Item_CurseScroll`): 각 클라이언트가 적 팀 전원에게 저주 이펙트(`PlayerController.PlayCurseEffect`, `E_CurseScroll`)를 `Value1`초 동안 보이고 캐릭터를 진한 보라와 연한 보라로 깜빡이게 물들이며(`CharacterTint`, 재질 에셋은 그대로이고 경기가 끝나면 바로 풀린다), 키 반전(`KeyReverse`)은 자기 캐릭터가 적 팀일 때만 건다. 쓴 사람의 이펙트는 두루마리 프리팹 안의 `CuresEffect`다.
- 블록 교환 두루마리(`Item_BlockChangeScroll`): 두 팀 상자의 팀과 색을 바로 바꾼다. 상자가 떠오르며 사라졌다가 바뀐 색으로 내려앉는 모습은 `BlockSwapMotion`이 반투명 복사본(`Resources/BlockFade`)으로 보여 주며(1.35초), 실제 상자의 위치와 충돌은 그대로다.
- 거미줄 폭탄(`Item_SpiderBomb`): 폭탄과 같은 아치 경로로 날아가 착지 지점 반경 `Value3` 안의 모든 블록(`Physics.OverlapSphere` → `BlockObject`)에 `BlockObject.LockBlock(Value2, 사용자의 상대 팀)`을 건다. 고정 중에는 그 팀 플레이어의 `Grab`이 거부되고, 이미 잡고 있던 그 팀 플레이어는 `ForceDeGrab`로 놓는다. 터진 자리에 거미줄 한 장(`BlockWeb`, 재질 `VFX_Web`)이 떨어져 고정된 블록 위에 얹히고, 고정이 끝날 때 가장자리부터 사라진다. 높이는 물리 천이 아니라 블록 위치로 계산하며, 우리 팀이 블록을 옮기면 다시 계산한다. 보이는 크기는 고정 반경의 75%(`radiusRate`)라, 범위 끝에 걸린 블록은 거미줄이 닿지 않아도 고정된다. 모양은 클라이언트마다 조금씩 다르다. 메시지 없이 각 클라이언트가 자기 화면의 착지 지점 기준으로 고정하므로 클라이언트마다 고정된 블록이 조금 다를 수 있다. 프리팹 모델은 먹물 폭탄과 같다(교체 필요). GameScene 값은 고정 3, 반경 2, 속도 2, 사거리 5다(임시값).
- 저주 주문서(`Item_CurseScroll`)는 스캔하지 않는다. 각 클라이언트에서 본인 플레이어가 사용자의 적 팀이면 `PlayerController.KeyReverse(Value1)`을 건다.
- **던진 아이템의 충돌:** `Route_Arc`가 매 프레임 `Items.TryStopThrow`를 불러, 폭탄 3종과 바나나가 벽·블록·바닥에 닿으면 멈춘다(캐릭터와 아이템은 지나친다). 윗면에 얹히면 착지로 보고, 옆면이면 폭탄과 먹물 폭탄은 그 자리에서 터지고(`IsExplodingAtWall`) 거미줄 폭탄과 바나나는 그 앞 바닥에 떨어진다. 미리보기도 같은 `TryGetThrowStop`을 쓴다. 각 클라이언트가 자기 화면의 블록 위치로 판정하므로, 블록이 움직이는 중이면 멈추는 자리가 조금 다를 수 있다.
- 사거리 표시: `RangeViewer`/`RangeArc`/`RangeCircle`은 테스트 씬(`ScriptTest`)에만 있고 GameScene에는 연결되지 않아 동작하지 않는다. 던질 위치는 `ThrowPreview`가 보여 준다: 내 캐릭터가 폭탄 3종이나 바나나를 준비한 동안(`ItemReady`, 기절과 탈진 제외) 경로를 눈에 보이는 폭이 5도쯤으로 벌어지고(`fanAngle` 7) 가장자리로 갈수록 옅어지는 상아색 띠로(단면을 휘어 꼭대기가 둥글고, 내려가는 쪽은 옅으며, 빛이 3초마다 천천히 흐른다), 멈출 자리를 원(폭탄은 반경 `Value3`, 바나나는 0.3)으로 그린다. 경로는 실제 던지기와 같은 `Items.GetThrowPoint`(폭탄은 `Route_Arc.GetPoint`, 바닥까지 떨어지는 바나나는 `GetFallPoint`), 자리는 `Items.TryGetThrowPreview`(바닥 높이와 구르는 거리 포함)로 구한다. 원은 `Resources/ThrowRange` 셰이더가 깊이 텍스처로 표면 위치를 구해, 터지는 자리에서 범위만큼 떨어진 바닥·벽·블록 표면에 입힌다(모서리에서 꺾인다). 면은 옅게만 칠하고, 범위 안에 있는 블록은 윤곽과 모서리에 가는 선을 그려 구분한다. 떨어지거나 맞는 자리는 점으로 찍는다. 깊이 텍스처는 URP 설정에 꺼져 있어 표시하는 동안만 내 캐릭터 카메라에서 켠다. 네트워크 메시지는 없고, 셰이더(`Resources/ThrowPreview`)가 직교 카메라(미니맵, 지시자 화면)에는 그리지 않는다. 투사체 경로: `BattleSystems/RouteMaker`(`Route_Arc`, `Route_Straight`)
- `ItemBase`/`TestItem`은 이전 구조이며 현재 흐름에서 쓰지 않는다.

### 6-4. 전투 판정 (`BattleSystems/`)
- `HitScan`(`Singleton`): 오버랩 스캔을 하고 스캐너의 `IHitScanner.AddTarget`에 대상을 넘긴다. 팀 구분과 `Hit()` 호출은 하지 않는다(아이템은 `Items.ScanHitTarget`에서 처리). `Team`, `ScanType` 등의 enum과 인터페이스도 이 파일에 있다.
- `HitScanner`: 아이템별 스캐너 컴포넌트

### 6-5. 퍼즐과 맵 (`PuzzleSystem/`, `BattleSystems/`)
- `MapManager.LoadMapData(i)`: `Resources/MapData/Map{i}.json`을 `JsonUtility`로 읽는다. 형식은 `{"blocks":[{blockNum,type,x,y,z}]}`이고, type 0은 Red 팀 블록, 1은 Blue 팀 블록이다. `PlaceBlocks`는 팀 블록도 `redBlock`/`blueBlock`(`Gift_Box_R`/`Gift_Box_B`, `BlockObject.myTeam` 설정됨)으로 생성한다. 일반 블록 프리팹의 `myTeam`은 `AllTarget`이다.
- `BlockManager`: `MapIdMessage`를 받아 블록 프리팹을 배치한다. 블록은 `Instantiate`로 생성한다. 생성은 코루틴(`PlaceBlocks`)으로 프레임당 시간 예산(`placeBudgetMs`, 기본 4ms) 안에서 나눠 하고, 끝나면 `IsMapReady`를 true로 바꾸고 `OnMapReady`를 호출한다. 시작 카운트는 `IsMapReady`를 확인하고 시작한다(`GameSceneManager.WaitMapReadyAsync`). 이벤트를 구독하는 곳은 아직 없다. 맵은 씬마다 한 번만 만들고, 다시 온 `MapIdMessage`는 무시한다. 측정용 `ProfilerMarker`(`BlockManager.ProcessMapData`/`LoadMapData`/`PlaceBlocks`/`PlaceBlocks.Instantiate`)가 있다.
- `BlockObject` / `TeamBlock`: 잡기와 이동이 가능한 블록. `GrabPoint`가 감지한다. 잡기 키를 누르면 `PlayerController.FindGrabTarget`이 감지 구 안의 블록 중 캐릭터 정면이 면 안쪽 방향과 45° 이내이고, 캐릭터 중심이 면 폭 안에 있으며, 면까지 0.8 이내인 면을 고른다. 정면에 없으면 정면의 캐릭터를, 그다음 몸 옆(정면에서 135° 이내, 면까지 0.5 이내)의 면을, 마지막으로 옆의 캐릭터를 고른다. 뒤쪽과 모서리는 잡지 않는다. 잡히면 그 면의 법선으로 이동 축(`GrabAxis`, 월드 x 또는 z)을 정하고 놓을 때까지 유지한다. 잡은 직후 0.1초 동안 캐릭터를 면 앞(면 + 몸 반지름 + 0.02)으로 옮기고(`UpdateGrabAlign`, 이 동안 입력 이동 없음), 몸은 `CharacterCamera`가 면을 마주보는 방향(`GrabYaw`)으로 돌린다. 옆으로 잡았으면 면과 나란한 방향으로 돌리고, 좌우 키로 밀고 당긴다. 잡은 동안에는 마우스 좌우 회전을 막아 몸 방향이 고정되고(상하 시야와 줌은 그대로), 잡은 플레이어와 그 블록 사이의 충돌만 `Physics.IgnoreCollision`으로 꺼 둔다(놓을 때 복구). 잡은 동안 플레이어 이동(`PlayerController.BasicMove`)은 이 축 성분만 남기고, `BlockMove` 코루틴이 매 프레임 입력 이동이 있었을 때(`ConsumeInputMove`)만 플레이어의 실제 위치 변화 중 축 성분만큼 블록을 앞뒤로 옮긴다(밀기와 당기기). 이동은 `transform.position`을 직접 바꾸므로, 옮기기 전에 `BlockObject.GetMovableDistance`(블록 `BoxCollider` 기준 `Physics.BoxCastAll`, 잡은 플레이어와 트리거는 무시)로 벽·다른 블록·다른 플레이어 앞까지만 옮기고, 잡은 플레이어의 이동도 같은 거리로 제한한다. 블록 Rigidbody는 `BlockObject.Awake`에서 키네마틱으로 바꾼다(프리팹 값은 동적). 그래서 잡지 않은 블록은 플레이어 몸이나 다른 블록에 밀리지 않는다. 잡기 없이 방향키로 블록 면을 향해 걸어도 민다(`PlayerController.TryPushBlock`): 캐릭터 캡슐을 이동 방향으로 쓸어(`CastBody`) 가장 먼저 닿는 것이 밀 수 있는 블록(`BlockObject.CanBePushedBy`: 잡힌 블록, 블럭교환 중, 거미줄 고정 제외)이고, 이동 방향이 면을 미는 방향과 45° 이내이며 캐릭터 중심이 면 폭 안이면(뒤로 걸을 때, 즉 이동 방향에 캐릭터 정면 기준 뒤쪽 성분이 있으면 밀지 않고 충돌로 막힌다: `IsMovingBackward`), 블록을 `GetMovableDistance`만큼 `BlockObject.PushMove`로 옮기고 캐릭터는 미는 축으로만 같은 거리를 움직인다(면과 간격 0.02 유지). 위치 결정과 전송은 미는 클라이언트가 하며, 미는 동안 `BlockMoveMessage`(0.05초 간격), 0.1초 동안 더 밀리지 않으면 `BlockNoMove`를 보낸다.
- `VictoryDecision`: 팀 블록이 골대에 들어오면 승리로 판정한다.
- 맵 크기 60x40과 팀 블록 좌표 (20.5, 10.5) / (40.5, 10.5)가 `CharacterPlacement`, `SpawnItem`, JSON에 중복으로 하드코딩되어 있다.

### 6-7. 지시자 역할 (`Server/Commander.cs`)
- **배정:** 호스트가 게임 씬 전환 직전(`SendChangeGameScene`)에 `SendRoleAssign`으로 팀마다 한 명을 랜덤으로 골라 `RoleAssignMessage`(`commanderSessions`, int 배열)를 보낸다. 접속한 사람이 1명인 팀은 지시자를 두지 않는다(1:1 매치는 지시자 없음). 샌드박스 모드에서 호스트가 빈자리에 채운 AI(`SetAIPlayer`, 세션 번호가 `SessionId.Reserve`보다 작다)는 지시하지 않으므로 지시자로 뽑지 않고 사람 수에도 넣지 않는다(`IsAISession`). 받은 쪽은 `PrevGameMessage`에서 송신자가 호스트일 때만(아래 재접속 참고), 매치에 있는 세션만 `BackEndMatchManager.commanderSessions`에 넣는다(`IsCommander`, `AmICommander`). 새 매치의 `GameSetup`에서 비운다. 배정 방식은 `SendRoleAssign` 한 곳에 있다.
- **캐릭터 없음:** `WorldManager.SetPlayerInfo`는 지시자 세션의 캐릭터를 만들지 않는다. 플레이어 번호(UI 순서), 닉네임, 시작 위치 번호는 그대로 하나를 차지한다. 내가 지시자면 `myPlayerIndex`를 내 세션으로 두고(자기 에코 필터용), `PlayerModelIdMessage`를 보내지 않으며, `Commander.SetCommanderView(true)`로 시점을 바꾼다. 지시자 세션의 `PlayerModelIdMessage`는 무시한다. `Gamemanager.currentPlayer`는 null이다.
- **지시자 시점(`SetCommanderView`):** 캐릭터 카메라(있으면), `ClientInputManager`, `InputManager`를 끄고, 씬의 `Main Camera`(`CameraMovement`)를 켜고, 미니맵 시야를 그 카메라로 바꾼다(`SetViewCamera`). `InputManager`는 `Gamemanager.InGame`/`AfterInGame` 이벤트로 불리므로 꺼져 있으면 키 메시지를 보내지 않게 했고, `WorldManager.IsMyPlayerMove`/`IsMyPlayerRotate`는 내 캐릭터가 없으면 false다. 캐릭터가 없으면 미니맵은 마커 없이 시야만 그린다(바닥 높이는 마지막 캐릭터 높이, 기본 0). 승패 이펙트(`VictoryDecision`)는 캐릭터가 없는 지시자의 팀을 매치 팀 정보(`GetTeamInfo`)로 정한다. 수행자 화면에서는 `Main Camera`가 내 캐릭터 카메라 뒤에 가려지므로, 켜 둔 채 아무것도 그리지 않게 한다(`SetScreenCameraDrawing`, 지시자가 되면 되돌린다).
- **블록 지시:** 지시자 시점에서 블록을 누르고(카메라 광선 → `BlockObject`, UI 위는 무시) 끌었다 놓으면(0.5 이상) 동서남북 중 가까운 방향으로 `BlockOrderMessage`(`playerSession`, `blockId`=맵 `blockNum`, `dirX`/`dirZ`)를 보낸다. 인게임(`InGame`, 종료 전)에서만 동작한다.
- **수신과 표시:** `WorldManager.OnRecieve`의 `BlockOrder` case가 송신자와 세션 일치를 확인하고, `ProcessPlayerData(BlockOrderMessage)`가 내 세션(보낼 때 이미 표시)·지시자가 아닌 세션·다른 팀·잘못된 방향·없는 블록을 무시한 뒤 `Commander.ShowOrder`를 부른다. 표시는 블록 윗면 위에 눕힌 청록색 코너 브래킷 4개와 브래킷 바깥의 방향 화살표이며 블록을 따라 움직인다. 이미지는 `Assets/Resources/Commander/BlockOrderMarker.png`(글로우 포함, Sprite Multiple)를 Sprite Editor로 자른 8개 스프라이트(`Arrow_Up/Down/Left/Right`, `Bracket_TL/TR/BL/BR`)이고, `Commander`가 씬에 없어 `Resources.LoadAll`로 불러온다. 브래킷 pivot은 브래킷 바깥 모서리라 블록 모서리에 그대로 놓는다. 비율을 유지하도록 가로세로 같은 배율로만 줄인다: 브래킷 한 변은 블록 짧은 변의 30%(0.2~0.5), 화살표는 0.85(글로우 제외). `SpriteRenderer` 5개. 화살표는 가리키는 방향으로 0.7초마다 0.12만큼 튀었다 돌아온다(`|sin|` 바운스, `LateUpdate`의 `UpdateMarkerPosition`). 위 모양은 지시자 시점(위에서 내려다봄)의 표시다. 수행자 시점(3인칭)에서는 블록 모양을 따라 감싸는 청록색 아웃라인과 블록 위에 띄운 `Arrow_Up` 화살표를 그린다. 아웃라인은 블록의 `MeshRenderer`마다 같은 메시를 두 번 더 그린다: `Resources/Commander/BlockOutlineMask.shader`(Geometry+9)가 블록이 보이는 픽셀을 스텐실(64)에 표시하고, `BlockOutline.shader`(Geometry+10)가 메시 중심에서 월드 축마다 0.04 밀어 키운 메시를 표시되지 않은 픽셀에만 그린다. 그래서 둥근 모서리에도 틈이 없고, 리본 같은 부속 메시가 있어도 블록 전체의 바깥 윤곽만 남는다. 바닥에 묻히는 아래쪽 테두리는 블록 바닥에서 0.04 높이까지 블록 위에 겹쳐 그린다(바닥 높이는 `_BottomY`로 매 프레임 넘긴다). 아웃라인 메시는 블록 렌더러의 위치·회전·크기를 매 프레임 따라간다. 화살표는 카메라를 바라보게 세우고 카메라 기준으로 돌린다(카메라 앞쪽 = 화면 위, 오른쪽 = 화면 오른쪽). 어느 쪽 모양인지는 표시를 만들 때의 `IsCommanderView`로 정하고, `SetCommanderView`로 시점이 바뀌면 보이는 표시를 새 모양으로 다시 만든다. 지시자마다 하나만 보이고(새 지시가 대신함) 10초 뒤 사라진다. 블록을 실제로 움직이는 것은 수행자다(지시는 표시만 한다).
- **시작할 때 팀 블록 안내(`ShowTeamBlock`):** `GameStart`를 받으면 수행자 화면에 자기 팀 블록의 위치를 위 수행자용 표시와 같은 방식(아웃라인 + 화살표)으로 3초 동안 보여 준다. 색은 노란색이고 화살표 이미지는 남색 외곽선을 두른 `Resources/Commander/TeamBlockArrow.png`다. 블록이 화면에 있으면 블록 위에서 아래를 가리키고, 화면 밖이면 화면 가장자리에서 블록 쪽을 가리킨다. 각 클라이언트가 자기 화면에만 그리며 메시지는 보내지 않는다. 지시자에게는 보이지 않는다.
- `Commander`는 씬에 없고 `Commander.GetOrCreate()`가 처음 필요할 때 만든다(GameScene과 함께 사라진다).
- **상태 창 UI:** 상태 창(`characterStats` 2개)에는 같은 팀 수행자들의 캐릭터를 보여 주고, 남는 창은 숨긴다(`WorldManager.UpdatePlayerModelUI` → `GameSceneManager.SetTeamStatUI`). 수행자 화면은 내 캐릭터가 첫 번째고 나머지는 플레이어 번호 순서다. 지시자는 캐릭터가 없어 어느 화면에서도 빠진다. 미니맵은 모두 켠다. 체력 바와 아이템 칸은 `WorldManager.LateUpdate`가 각 창 플레이어의 `CurHP`/`MaxHP`와 `curItems`를 읽어 채운다(`SetStatHp`, `SetStatItem`). 피해는 맞은 플레이어 본인의 클라이언트에서만 적용되므로, 체력이 바뀐 플레이어가 `PlayerHpMessage`로 현재 체력을 알리고(`PlayerController.SendHpIfChanged`, 최대 0.1초에 한 번) 다른 클라이언트는 `CurHP`에 넣어 표시한다. 아이템이 없거나 이미 쓴 아이템이면 비운다. 아이콘은 `10.ScriptableObject/SkillIconObjects`에서 에셋 이름이 `ItemCode`와 같은 것을 쓰므로, 아이템을 추가하면 `GameSceneManager.itemInfos`에도 연결한다. 하늘색 바(`SkillBarImage`)는 스태미나다(`SetStatSp`). 스태미나는 알리지 않으므로 동료의 바는 가득 찬 채로 보인다. 빈 칸에는 다음 아이템까지의 진행을 채움으로 보여 준다(`SetStatItem`의 `chargeRatio`, `PlayerController.ItemGiveRatio`). 쓴 아이템의 효과가 남아 있는 동안은 0이다. 동료의 진행은 메시지 없이 이 화면에서 칸이 빈 때부터 잰 값이다.
- **재접속:** 호스트는 재접속(`ProcessSessionOnline`)과 호스트 변경(`OnChangeSuperGamer`) 때 보내는 `SendGameSyncMessage`에서 `GameSyncMessage`보다 먼저 지금 역할(`SendCurrentRoles`)을 다시 보낸다. 재접속한 클라이언트는 `hostSession`이 갱신되기 전일 수 있으므로, 역할 배정은 송신자가 `hostSession`이거나 받은 매치 정보에서 방장(`m_isSuperGamer`)이면 받아들인다. 게임 씬 로딩 전에 받으면 `SetPlayerInfo`가, 캐릭터를 만든 뒤 받으면 `WorldManager.ApplyCommanderRoles`가 반영한다. 위치 싱크(`GetNowGameState`/`ProcessSyncData`)는 캐릭터를 세션 번호 순서로 맞추고, 개수가 다르면 범위 안만 적용한다.
- **탈주:** 모든 클라이언트가 접속이 끊긴 세션을 기록한다(`offlineSessions`, `OnSessionOffline`/`OnSessionOnline`). 게임 중(`Start`, `InGame`) 세션이 끊기면 호스트가 `ReleaseCommandersWithoutPerformer`로 팀마다 접속한 수행자가 남았는지 보고, 없으면 그 팀 지시자를 수행자로 바꿔 역할을 다시 보낸다. 새 호스트도 `SendGameSyncMessage`에서 같은 확인을 한다. 나간 지시자는 그대로 두고(돌아오면 다시 지시자), 새 지시자를 뽑지 않는다. 처음 배정할 때도 끊긴 세션은 고르지 않는다. 진행 중인 매치에 매칭 대기 유저를 채워 넣는 기능은 뒤끝 매치에 없다(매치메이킹은 새 방만 만들고, 샌드박스는 매칭 시점에 AI로 채운다). AI 플레이어(테스트용)는 끊기지 않는 수행자로 센다.
- **팀원 이탈 선택:** 게임 중(`InGame`) 같은 팀 사람의 접속이 끊기면 `TeamLeaveUI`(`GameSceneManager`가 붙임)가 화면 오른쪽 위에 얇은 창을 띄운다. 기다리는 시간(`teammateWaitTimes`) 동안은 재접속을 기다리며(이때 나가면 탈주) 버튼 자리에 남은 시간만 보여 주고(누를 수 없음), 다 지나면 "대기실로" 버튼(`L` 키, 설정에서 바꿀 수 없음)으로 바뀐다. 시간은 `BackEndMatchManager.UpdateTeammateWait`가 잰다: 처음에는 2분이고, 끝까지 기다린 뒤 돌아왔다가 또 나가면 1분, 그다음부터는 기다리지 않고 바로 버튼이 나온다. 2분이 되기 전에 돌아왔다가 나가면 다시 2분이다. 한 번 끝까지 기다렸으면 팀원이 돌아와 있는 동안 나가도 탈주가 아니다. 창은 `MenuUI.CreatePopup`으로 나가기 확인 창을 본떠 만든다. 각자 자기 화면에서 고르며 메시지는 보내지 않는다. "대기실로"는 나가기 확인 창(`MenuUI.OpenQuitWarning`)을 거쳐 메인 메뉴로 가고 탈주로 처리되지 않는다. 누르지 않으면 계속하고, 나간 사람이 모두 돌아오거나 경기가 끝나면 창을 닫는다. 창 위의 클릭은 `ClientInputManager`가 게임 조작으로 받지 않는다.
- **게임 중 역할 반영(`ApplyCommanderRoles`):** 지시자가 된 세션은 캐릭터를 지우고(내 캐릭터면 `currentPlayer`를 비운다), 수행자가 된 세션은 그 세션의 시작 위치에 캐릭터를 만든다(`SpawnPlayer`, 내 캐릭터는 내 모델, 다른 세션은 알고 있는 모델). 내 역할이 바뀌면 시점을 바꾸고, 수행자가 되면 내 모델 번호(`PlayerModelIdMessage`)를 보낸다.
- 블록 선택과 끈 방향 계산은 `Commander.PickBlock`, `Commander.GetDragDirection`(static)으로 나뉘어 있다. 선 셰이더 `Sprites/Default`는 `GraphicsSettings`의 Always Included Shaders에 있어 빌드에서도 쓸 수 있다.

### 6-8. 샌드박스 AI 플레이어 (`CharacterControllSystem/SandboxAI/`)
- **조종:** `WorldManager.SpawnPlayer`가 AI 세션(`IsAISession`)의 캐릭터에 `SandboxAIPlayer`를 붙인다. 호스트에서만 `PlayerController.SetAIControl`로 조종하고(`IsAIControlled`), 다른 클라이언트는 받은 위치를 따라간다. 호스트가 바뀌면 새 호스트가 이어받는다. AI는 `AxisX`/`AxisY`, 달리기, 몸 방향만 정하고 이동·충돌·블록 밀기·스태미나·기절은 사람과 같은 `PlayerController` 코드가 처리한다. `GameState.InGame`이고 승패가 정해지기 전에만 움직인다.
- **네트워크:** 메시지 형식은 그대로다. 호스트가 AI의 세션 번호로 `C_MovementData`, `PlayerHpMessage`, `PlayerDownedMessage`, `RunEffect`를 보낸다. 받는 쪽은 `WorldManager.IsAllowedSender`로 "본인" 또는 "AI 세션을 호스트가 대신 보낸 것"만 받는다. 움직이는 AI는 사람과 같이 0.05초마다, 멈춘 AI는 1초마다 보낸다.
- **길 찾기(`SandboxAIMap`):** 걷는 길은 0.25 격자 A*, 팀 블록을 미는 순서는 1칸 격자에서 (블록 칸, 미는 방향) 단위로 찾는다. 방향 전환과 일반 블록 치우기는 비용으로 치고, 벽·상대 팀 블록·치우지 못한 블록은 막힌 칸이다. 골대는 `VictoryDecision.TryGetGoalBounds`로 얻는다.
- **판단(`SandboxAIPlayer`):** 팀마다 한 명이 팀 블록을 밀고(운반 담당), 나머지는 길을 막는 일반 블록을 치우거나 길 밖에서 따라간다. 사람 팀원이 팀 블록을 밀거나 잡고 있으면 AI는 운반을 맡지 않는다. 실패한 방향은 잠시 기억해 다시 시도하지 않는다.
- **아직 없는 것:** 아이템 지급과 사용, 상대 방해.

### 6-6. 오브젝트 ID
`IObjectId`(`Gamemanager.cs`): 플레이어 100~999, 아이템 1000~9999, 블록 10000~99999.

---

## 7. 지원 시스템

| 시스템 | 실제 사용 경로 | 비고 |
|---|---|---|
| 사운드 | `AudioManager`(LoginScene, DDOL): 씬 이름과 같은 이름의 BGM 클립을 재생하고, SFX 배열 4개를 가진다. 캐릭터·아이템 효과음은 `PlayCharacterSound`/`PlayItemSound`(클립 이름, 위치)로 재생하며 내 캐릭터에서 20 이상 떨어지면 들리지 않는다. 설정은 `persistentDataPath/audioSettings.json`에 저장한다 | `Soundmanager`, `AudioBootStrapper`, `CloneSpeaker`는 사용하지 않는다. `SoundPool`/`LoginSoundSpeaker`는 UI 클릭음을 낸다. GameScene의 `AudioListener`는 씬의 `Main Camera`에 있고 역할과 관계없이 켜져 있다(캐릭터에는 없다) |
| 이펙트 | `EffectManager.Inst` → `EffectPool`(`ObjectPoolingManager` 위임) → `EffectPlayer`, `EffectCode`로 식별 | GameScene에만 배치. 풀에 이펙트 12종을 등록했다. 위치에 한 번 재생할 때는 `EffectManager.PlayOnce`를 쓴다(KNOWN_ISSUES KI-002) |
| 풀링 | `ObjectPoolingManager.instance`(GameScene): prefab 이름을 키로 쓰고, Inspector 리스트로 `Awake`에서 미리 생성한다 | 이펙트와 아이템만 사용한다 |
| UI | 씬마다 매니저가 따로 있다(`GameSceneManager`, `MainMenuManager`, `LoadResultUI`/`ResultUI`). 결과 창은 씬의 `ResultUI/Result`를 `LoadResultUI`가 채운다: 팀 그림과 팀 색 줄에 이름, 캐릭터 얼굴(`showPortrait`, 지시자는 매칭 전에 고른 캐릭터에 확성기 `Resources/Commander/CommanderBadge`를 붙임), 역할 표시(`showRole`, 역할을 나눈 경기만)를 넣고 내 줄은 노란 띠와 노란 이름으로 표시한다. 승패 그림은 원래 비율로 그린다. 공통 설정은 `SettingsController`(ESC 패널), `GraphicManager`(PlayerPrefs `DisplayMode`/`ResolutionIndex`/`BrightnessExposure`, 밝기는 전역 Volume의 노출값으로 조절해 3D 화면에만 적용, Win32 P/Invoke), `KeyController` | `UIManager`는 대부분 주석 처리되어 있다 |
| 텍스트 스타일 | `StyledText` → `FontStyleData`(SO). `StyleManager`는 이름으로 스타일을 찾는 용도 | `StyleManager`가 씬에 없다. Swagger 글꼴은 `SDSwaggerTTF SD` 하나만 쓰고, 외곽선·두께가 다르면 폰트를 복제하지 않고 머티리얼 프리셋(`SDSwaggerTTF SD - *.mat`)을 만들어 `FontStyleData.baseMaterial`에 넣는다 |
| 카메라 | `BasicCamera` → `CharacterCamera`/`SpringArmCamera`. 캐릭터 카메라 구조는 `BasicPlayer`(크기 0.85, 강아지·도마뱀도 이 값을 물려받는다) → `CameraPoint`(피벗, 캐릭터 기준 (0, 0.66, -1)이라 캐릭터 크기를 따라 낮아지고 가까워진다, `CharacterCamera` + `CameraCollision`) → `Camera`. `CharacterCamera.Update`가 회전(피벗 상하, 캐릭터 좌우)과 줌 거리로 카메라 `localPosition`을 정하고, `CameraCollision.LateUpdate`가 캐릭터 몸 중심(피벗 높이)에서 그 위치까지 근평면 크기 구로 `SphereCast`해 장애물 앞으로 바로 당기고 벗어나면 0.2초에 걸쳐 돌아간다(회전은 바꾸지 않음). 검사 레이어 기본값은 TransparentFX·Ignore Raycast·캐릭터(3)·Water·UI·Effect를 뺀 전부(블록은 실행 중 레이어 8), 자기 캐릭터 콜라이더와 트리거는 무시한다. 근평면은 0.05로 바꾸고, 카메라가 몸 중심에서 0.35보다 가까우면 내 캐릭터 메시를 그림자만 남기고 숨긴다. `CharacterCamera` 자체의 `crashMask`(ground만) Raycast는 그대로 남아 있다 | Cinemachine 패키지가 설치되어 있다. GameScene의 `Main Camera`(직교, depth -1)와 `Minimap Main Camera`에는 화살표 키·화면 끝 마우스로 움직이는 `CameraMovement`가 붙어 있다 |
| 미니맵 | GameScene `UI Canvas/MinimapUI`의 `MinimapViewport`: 시작할 때 `Minimap Camera`를 맵 영역(`mapMin`~`mapMax`, 기본 `MapArea` x -2.5~62.5, z -2.5~42.5: 플레이 영역과 둘레 테두리 벽 한 줄) 중심 위에 놓고 직교 크기·비율을 맵에 맞춘다. 맵 전체를 매 프레임 그리면 비용이 크므로 세로 띠 8개(`stripCount`)로 나눠 한 프레임에 한 띠씩 그리고, 그림자는 그리지 않는다. 렌더 텍스처는 맵 이미지(`RawImage`)의 픽셀 크기로 실행 중에 만들고 크기가 바뀔 때만 다시 만든다. 내 캐릭터(`Gamemanager.Inst.currentPlayer`) 위치·방향 마커와 시야 네모를 `MinimapShape`(MaskableGraphic)로 그린다. 수행자의 네모는 내 캐릭터를 가운데에 둔, 지시자 시야와 같은 크기(세로 20, 가로는 화면 비율)이고 맵 밖으로 나가지 않게 안쪽으로 민다. 지시자의 네모는 지시자 카메라 화면 네 모서리 광선을 바닥 평면과 교차시킨 영역이다. 시야 밖은 맵 이미지를 어둡게(`outsideViewTint`) 하고, 시야 모양을 `Mask`로 써서 그 안에만 같은 텍스처를 원래 밝기로 다시 그린다. 지시자 시점에서는 `SetViewCamera`로 그 카메라를 지정한다. 맵은 `MinimapTone` 셰이더(`Resources/Minimap`)로 바닥·블록·벽 색을 정리해 그리고(실제 맵 재질은 그대로), 두 팀의 팀 블록과 탈출구를 팀 색 아이콘으로 표시한다. `MiinimapUI`가 미니맵 키(`KeyAction.Map`, 기본 M)를 누를 때마다 켜기 → 확대 → 끄기 순서로 바꾸며(메뉴와 결과 화면에서는 받지 않음), 끄면 `Minimap Camera`도 끈다. 확대(`SetZoomed`)는 창 크기를 그대로 두고 보여 주는 영역(`uvRect`)만 2.5배(`zoomScale`, 26×18) 좁히고 텍스처 해상도를 그만큼 높여 내 캐릭터(지시자는 지시자 카메라)를 따라간다. 맵 밖은 찍지 않고, 시야 네모는 숨기며, 화면 밖의 아이콘은 그 방향 가장자리에 작게 붙인다. 키 표시는 맵을 가리지 않게 필요할 때만 나온다: 꺼져 있으면 구석에 `M 미니맵`, 게임이 시작되면 창 위에 5초 동안 `M 확대`, 처음 확대하면 5초 동안 `M 끄기`. 창은 화면 왼쪽 아래 구석에 붙어 있고(맵 491×340), 위쪽과 오른쪽 테두리와 키 표시는 시작할 때 코드로 만든다. 미니맵 창(Mask와 부모 패널)의 너비는 `Awake`에서 맵 비율에 맞춰 줄이거나 늘린다(높이와 왼쪽 끝 유지). 예전 시점 상자(`MainRawImage`와 그 오버레이)와 `Minimap Main Camera`는 시작할 때 끈다. 접기·펴기는 `MiinimapUI.ToggleMinimap` | `MinimapMovement`(꺼짐), `CameraSize`·`MinimapController`(씬에 없음)는 쓰이지 않는다 |
| 마우스 감도 | LoginScene `Settings Canvas`의 조작법 탭 맨 위 슬라이더(`MouseSensitivity`). 가운데가 1배, 양 끝이 1/4배와 4배이고 `PlayerPrefs`의 `MouseSensitivity`에 저장한다. `ClientInputManager.MouseAxis`가 `MouseSensitivity.Rate`를 곱한다. 시작 전(`Ready`, `Start`)에는 이동, 회전, 키 입력을 받지 않는다(`IsBeforeStart`) |
| 로그 | `Utility/Logger.cs`: 에디터와 Development 빌드에서만 호출된다 | `Debug.Log`와 함께 쓰인다 |
| 스레드 | `Battlehub.Dispatcher`: SDK 콜백을 메인 스레드로 넘긴다 | |

---

## 8. 테스트 씬

`01.Scenes/TestScenes/`의 씬은 다음과 같다.
| 씬 | 용도 |
|---|---|
| `TestServer` | 서버 단독 테스트. `BackendManager`가 있다 |
| `ScriptTest` | 아이템, 이펙트, 블록 통합 테스트 |
| `HitScanTest` | 히트 판정 테스트 |
| `EffectTest` | 이펙트 테스트 |
| `FirstLoading` | `ClientManager` 프리팹 사용 |
| `Map(Test)` | 맵 테스트 |
| `New Scene` | 이름만 있는 씬 |
| `SingleTest` | 서버 없이 GameScene을 1인으로 실행하는 개발용 씬. Build Settings에는 없다 |

### 싱글 테스트 (`SingleTest`)

- 사용법: 에디터에서 `01.Scenes/TestScenes/SingleTest`를 열고 Play. LoginScene과 서버 초기화, 로그인, 매치메이킹을 거치지 않는다.
- `SingleTestLauncher`가 `Gamemanager`(LoginScene과 같은 값)와 `BackEndMatchManager`(+ `SingleTestRoleSwitcher`, `SingleTestSkillPanel`)를 만들고 `StartOfflineMatch()`를 호출한 뒤 `GameScene`을 연다.
- 오프라인 매치(`BackEndOfflineMatch.cs`, `BackEndMatchManager` partial):
  - 1인 매치 정보: 세션 `SessionId.None`(`SessionInfo.Local`), 호스트, 팀 0, 닉네임 `SingleTest`, `TeamOnTeam`
  - `SendDataToInGame`은 서버로 보내지 않고 `HandleMatchRelay`로 되돌린다(서버의 에코 브로드캐스트를 대신함). `PollingCoroutine`이 처리한다.
  - 서버 핸들러 등록, `MatchEnd`, `LeaveGameServer`는 하지 않는다. 결과 업로드는 성공으로 처리하지 않는다.
  - 게임 코드는 내 세션 ID를 `BackEndMatchManager.GetMySessionId()`로 얻는다. 서버를 초기화하지 않으면 `Backend.Match`가 null이기 때문이다.
- 에디터와 Development Build에서만 동작한다(`#if UNITY_EDITOR || DEVELOPMENT_BUILD`). 정식 빌드에서 `IsOfflineMode`는 항상 false다.
- 유저 데이터는 서버에서 읽지 않고 `BackendGameData`의 기본값을 쓴다.
- 매칭 대기 이미지(10초)와 시작 카운트다운(10초)은 건너뛴다. `GameSceneManager`가 카운트 0과 `GameStart` 메시지를 보내고 `GameTimer`를 시작한다.
- 역할 전환(`SingleTestRoleSwitcher`): **F1** 지시자 시점, **F2** 수행자 시점(기본).
  - 전환은 정식 지시자와 같은 `Commander.SetCommanderView`를 쓴다(6-7). F1 상태에서는 블록 지시 입력도 켜진다(1인 매치라 표시는 내 화면에만 보인다).
  - 지시자: 내 캐릭터 카메라, `ClientInputManager`, `InputManager`를 끈다. 미니맵은 그대로 보이고, 시야 표시는 `MinimapViewport.SetViewCamera`로 `Main Camera`가 보는 영역을 그린다(마커는 캐릭터 위치). 씬의 `Main Camera`(직교, `CameraMovement`: 방향키, W/A/S/D, 화면 끝 마우스)가 보인다. `CameraMovement`는 지시자일 때만 켠다. 직교 카메라는 화면 가장자리가 `MapArea` 밖으로 나가지 않게 움직인다(비율과 무관).
  - 시점과 조작만 바꾼다. 캐릭터는 맵에 남고, 역할 정보는 바뀌지 않는다. 오프라인 매치는 역할 배정을 하지 않는다(`SendChangeGameScene`을 거치지 않음).
- 스킬(아이템) 테스트 창(`SingleTestSkillPanel`): **T**로 열고 닫는 IMGUI 창. 게임 UI(Canvas)와 분리되어 있다.
  - 목록은 `ItemCode` 순서와 `SingleTestLauncher.skillIcons`(`10.ScriptableObject/SkillIconObjects`의 `ItemInfo`)로 만든다. `ItemSystem.GetItemByCode`가 null이면 `[미등록]`(현재 없음), `ItemCode`가 없으면 `[미구현]`(현재 없음)으로 표시하고 고를 수 없다.
  - 사용법: 목록에서 아이템을 고르고 **Q**(지급) → **E**(준비) → **F**(사용). 창에 버튼은 없다. 지급은 `PlayerController.GetItem(code)` + `GetItem` 메시지, 준비·사용은 게임의 E/F 입력 그대로다. 준비·사용 조건(기절, 상태)과 사용 중인 아이템(지속 효과가 끝나 반납될 때까지 새 아이템 불가)은 기존 판정을 따른다.
  - 테스트용 우회는 무작위 지급 대신 고른 아이템을 지급하는 것과, 쓰지 않은 보유 아이템을 풀로 돌려보내고 교체하는 것뿐이다.
  - **Q**는 고른 아이템을 지급까지만 한다(손 위치에 꺼진 상태로 붙는다). E(준비, 이때 손에 보인다) → F(사용)로 직접 쓴다. 아이템을 골라 둔 동안 Q는 무작위 대신 고른 아이템을 지급한다(창을 닫아도 유지, 고른 항목을 다시 누르면 해제). 패널이 `DefaultExecutionOrder(-100)`으로 `ClientInputManager`보다 먼저 지급하므로 그쪽 무작위 지급은 `GiveItem`의 보유 검사로 무시된다.
  - 창이 열린 동안에는 마우스 입력만 막는다: 내 캐릭터의 `CharacterCamera`를 끄고(회전·줌 정지), `KeySetting.keys`의 Attack·Grab을 `KeyCode.None`으로 비운다. 키보드(이동, Q/E/F 등)는 그대로 동작한다. 닫으면 열기 전 상태로 되돌린다.
- 상대 팀 더미(`SingleTestDummy`): 아이템 효과는 맞은 캐릭터 본인의 클라이언트(`currentPlayer`)에서만 적용되므로, 1인 테스트에서는 상대가 나에게 써야 효과를 볼 수 있다.
  - **F3**: 내 정면에 상대 팀 더미 생성/제거. `WorldManager.playerPrefeb[0]`을 카메라를 끈 채로 만들고 `myTeam`을 내 상대 팀으로 둔다. `Player.Initialize`는 매치 세션 정보가 필요해 호출하지 않는다.
  - **F4**: 더미가 테스트 창에서 고른 아이템을 나에게 쓴다. 다른 플레이어의 메시지를 받았을 때와 같은 `GetItem(code)` → `ExecuteItemReady(true)` → `ExecuteItemUse()`를 쓰고, 사용 직전에 아이템 사거리(`Value5`, 없으면 3m)만큼 떨어진 내 정면으로 옮긴다(원격 캐릭터처럼 `curNetPos`/`curNetRot`을 따라간다).
  - 메시지를 보내지 않고 `WorldManager`의 플레이어 목록과 매치 세션에 넣지 않는다(동기화, 점수, UI 영향 없음).

자동화 테스트는 없다. 멀티플레이는 ParrelSync로 에디터를 복제해 확인한다.
