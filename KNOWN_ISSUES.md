# ZooFight 알려진 이슈

코드 분석으로 찾은 결함, 위험 요소, 데드 코드 목록이다. **아직 아무것도 수정하지 않았다.**

## 사용 규칙
- 기준: 2026-12-18, `feature-Y` 작업 트리(미커밋 변경 포함). 라인 번호는 바뀔 수 있으므로 수정 전에 다시 확인한다.
- 경로는 `ZooFight-Project/Assets/02.Script/` 기준이다.
- AI는 다른 작업 중에 이 목록의 항목을 발견해도 **요청 없이 고치지 않는다**(CLAUDE.md 2장). 수정은 항목별로 따로 요청받아 진행한다.
- 항목을 수정하면 `상태`를 `수정됨 (커밋/PR)`으로 바꾸거나 행을 삭제한다. 새로 발견한 이슈는 다음 번호로 추가한다.

**근거 표시**
| 표시 | 의미 |
|---|---|
| 재확인 | 문서 작성 시 해당 코드 라인을 직접 다시 읽어 확인함 |
| 분석 | 코드 분석에서 file:line 근거와 함께 확인됨(재확인은 하지 않음) |
| 추정 | 정황상 가능성이 높지만 실행이나 에디터로 확인하지 않음 |

**심각도:** 높음 = 크래시, 진행 불가, 데이터 손실 / 중간 = 잘못된 동작 / 낮음 = 성능, 품질, 유지보수

---

## 1. 결함 — 높음

| ID | 위치 | 내용 | 근거 | 상태 |
|---|---|---|---|---|
| KI-001 | `Gamemanager.cs:98-150` | `RedTeamPlayers`, `BlueTeamPlayers`, `SpawnObject`, `ActiveObjects` 등의 Dictionary를 생성하는 코드가 없다(public이지만 Unity는 Dictionary를 직렬화하지 않는다). `GetTeam(...).Add`, `Refresh*`, `PlayerIdToGetPlayerController` 등에서 NRE가 발생한다 | 재확인 | 미수정 |
| KI-002 | `EffectSystem/EffectManager.cs` + 씬 배치 | GameScene에 `EffectManager` 프리팹 인스턴스를 배치했고, `EffectPool`에 `E_Bomb_Explose`, `E_BlockChangeScroll`, `E_IncreseStatus`, `E_DecreseStatus`를 등록했다. 2026-12-23에 착지·달리기·타격·보호막·바나나·먹물·거미줄·저주 이펙트 8종을 더 등록했다. 파일명이 `Effectmanager.cs`일 때는 Unity가 이 스크립트를 첫 클래스 `EffectSetting`으로 인식해 씬과 프리팹에서 컴포넌트가 제거됐는데, 파일명을 `EffectManager.cs`로 바꿔 해결했다(guid 유지). 남은 문제: `E_PowerDrink` 등 나머지 코드는 프리팹이 없어서 `GetEffectObject`가 null을 반환한다(null이면 이펙트 없이 진행한다. 기절은 풀 대신 `BasicPlayer` 프리팹 안 `StunPoints/EF_Stun`을 기절하는 동안 재생한다. 이 사본은 생성 직후 저절로 재생되지 않게 Play On Awake를 프리팹 오버라이드로 껐다). `EffectManager`가 `base.Awake()`를 호출하지 않으므로 DDOL이 아니고 씬마다 새로 생성된다(KI-060) | 분석 | 일부 수정 |
| KI-003 | `Server/World/WorldManager.cs` (`GameTimer`, `SendGameEndOrder`) | 게임 타이머가 끝나면 `GameStartMessage`를 보내 게임이 끝나지 않았다. `GameTimeOverMessage`를 보내도록 고쳤고, 수신도 같은 타입으로 파싱한다. `GameEnd`는 호스트만 보내도록 확인을 추가했다(전에는 모든 클라이언트가 보내 결과 처리가 중복됐다) | 재확인 | 수정됨 |
| KI-004 | `Server/BackEnd/BackendGameData.cs:145-149` | `action?.Invoke()`가 `#if DEBUG \|\| UNITY_EDITOR` 안에 있어서 릴리스 빌드에서는 저장 완료 콜백이 실행되지 않는다. 현재 유일한 호출자 `CharacterSwitcher`(:39)는 콜백 없이 `GameDataUpdate()`를 호출하므로 지금은 영향이 없다. 콜백을 넘기는 코드를 추가하면 드러난다 | 재확인(2026-12-19 호출자 확인) | 수정함 (2026-12-30, `#if` 밖으로 옮김) |
| KI-005 | `Server/BackEnd/BackEndMatchManager.cs:875-876` | `FirstOrDefault` 결과가 null일 수 있는데 `result.Equals(...)`를 호출해 NRE가 난다. `result == null` 검사로 바꿔 호출하는 쪽(`BackEndMatch.cs`)의 "매치 정보를 불러오는 데 실패" 처리가 실행된다 | 재확인 | 수정됨 |
| KI-006 | `Server/BackEnd/BackEndServerManager.cs:135` | `OnPrevBackendAuthorized`를 호출하는 곳이 없어 `myNickName`, `myIndate`가 비어 있다. 이 값을 `BackEndMatchManager.cs:304,623`, `RoomUI.cs:35`에서 사용한다 | 재확인(호출자 없음) | 미수정 |
| KI-007 | `Server/UI&ServerTest/RoomUI.cs:18-22,32` | `readyRoomObject`, `readyUserListParent`가 private인데 할당되지 않아서 `CreateRoomResult(true)`에서 NRE가 난다 | 분석 | 미수정 |
| KI-008 | `BattleSystems/BlockObject.cs` | `myBlockData`를 생성하지 않아서 `Grab()`에서 NRE가 났다. 처음 사용할 때 생성하도록 고쳤고, 블록 위치를 `BlockMoveMessage`/`BlockNoMove`로 동기화한다 | 분석 | 수정됨 |
| KI-009 | `BattleSystems/BlockObject.cs:147` | `CreateBlockId()`가 `BlockId != -1`이면 빈 `while` 루프에 들어가 **무한 루프**가 된다. 코드, 씬, 프리팹에 호출하는 곳이 없어 지금은 실행되지 않는다(블록 ID는 `IdInsert`로 넣는다). 새 코드에서 부르지 않는다 | 재확인 (2026-12-30 호출자 없음) | 미수정 |
| KI-010 | `DataScripts.cs:77-90` | `PlayerProfiles.mycharacter`의 getter가 자기 자신을 반환해서 호출하면 무한 재귀(StackOverflow)가 일어난다 | 재확인 | 미수정 |
| KI-011 | `UISystems/StyledText.cs`, `FontStyleApplicator` | `StyleManager`가 씬에 없어 빈 인스턴스가 생성된다. `styles` 리스트가 null이라 `FontStyleApplicator.Awake`에서 NRE가 날 수 있다 | 분석 / 실제 발생은 추정 | 미수정 |
| KI-012 | `EssentialScript/ClientInputSystem/KeyInputMapper.cs` | `ClientInputManager.prefab`이 이 파일의 guid를 컴포넌트로 참조하지만, 파일에 `KeyInputMapper` 클래스가 없다(static `KeySetting`과 enum만 있다). Missing Script가 생긴다 | 재확인(클래스 없음) / 에디터 경고는 추정 | 미수정 |
| KI-081 | `CharacterControllSystem/PlayerController.cs` (`ExecuteDownAction`, `Jump`, `OnCollisionEnter`) | **수정됨.** 공중에서 쓰러지면 `isJump`가 남아 일어난 뒤 `MoveStateCheck`가 아무것도 하지 않아 Recovery 상태에 계속 머물렀다(이동·아이템 불가). 이때 Space를 누르면 힘 없이 Jump 상태에 들어가 땅 위에서는 착지가 일어나지 않아 그대로 굳었다. 블록(레이어 8) 위에 착지해도 ground 레이어만 착지로 봐서 Jump 상태가 끝나지 않았다(아이템 준비 불가). 쓰러질 때 점프를 끝내고, 위를 향한 접촉면도 착지로 보고, 아이템 사용·쓰러짐·일어남 중에는 뛰지 않게 했다. 싱글 테스트에서 재현과 수정 후 동작을 확인했다 | 재확인 | 수정됨 |
| KI-111 | `Server/BackEnd/BackEndInGame.cs` (`IsAISession`, `ReadyToLoadRoom`, `RemoveAISessionInGameResult`) | 뒤끝 `SessionId`는 `uint32`인데 `int`로 바꿔 `Reserve`(94)와 비교한다. 세션 번호가 2^31 이상인 사람은 음수가 되어 AI로 판정된다. 샌드박스 경기에서 사람이 승자·패자 목록에서 빠졌고, 그 결과를 업로드한 직후 서버 연결이 끊긴 것을 로그로 확인했다(KI-112). 코드상 AI 조종 컴포넌트 부착, 지시자 후보와 사람 수, 메시지 송신자 확인에도 영향이 있고 샌드박스가 아닌 경기도 해당한다(플레이로는 확인하지 못함). `int` 변환 없이 비교하게 고쳤다 | 로그, 재확인 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-112 | `BackEndMatchManager.cs` (`OnLeaveInGameServer`), `PlayerController.cs` (`StatusPolling`), `BackEndInGame.cs` (`SendDataToInGame`) | 결과 화면에서 나갈 때 `OnMatchResult` 없이 서버 연결이 끊기면 상태를 바꾸는 코드가 없어 결과 화면에 멈춘다. 다시 나가기를 눌러도 `isMatchEndRequested` 때문에 무시된다. 그동안 `StatusPolling`이 연결 확인 없이 계속 보내 `Exception: Not connected.`가 반복된다. 확인된 계기는 KI-111이다. 응답을 기다리는 중이거나 그 전에 끊기면 메인 메뉴로 나가고, 연결이 없으면 보내지 않게 고쳤다. 이때 경기 결과는 서버에 올라가지 않을 수 있다 | 로그, 재확인 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-113 | `Server/BackEnd/BackEndInGame.cs` (`RemoveAISessionInGameResult`) | AI 세션을 승자와 패자 목록에서만 빼고 무승부 목록(`m_draws`)에서는 빼지 않았다. 샌드박스 경기가 무승부로 끝나면 AI 세션이 결과에 섞여 업로드됐다. 무승부 목록에서도 빼게 고쳤다. 서버가 전에 어떻게 처리했는지는 확인하지 못했다 | 재확인 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |

## 2. 결함 — 중간

| ID | 위치 | 내용 | 근거 | 상태 |
|---|---|---|---|---|
| KI-020 | `NetworkIOSystem/DataParser.cs:11` | 송신은 `Encoding.UTF8`, 수신은 `Encoding.Default`였다. Unity 2022.3.13f1의 Mono에서는 `Encoding.Default`가 UTF-8이라 한글이 깨지지 않았다. 실행 환경에 따라 달라지지 않게 수신도 `Encoding.UTF8`로 맞췄다(메시지 형식은 그대로다) | 재현 (2026-12-30) | 수정함 (2026-12-30) |
| KI-021 | `Server/BackEnd/BackEndInGame.cs:142-144` | 404 처리에서 `ChangeScene("LOBBY")`를 호출하는데, 실제 씬 이름은 `MainMenuScene`이라 "알수없는 씬"으로 끝난다. 상태 코드도 `"statusCode : 404"` 문자열로 비교한다. 비교가 맞지 않아 이 분기는 실행되지 않고, 정상 종료는 `OnMatchResult` → `GameState.Result`가 메인 메뉴로 보내므로 현재 플레이 영향은 확인되지 않았다(2026-12-29) | 재확인 | 미수정 |
| KI-022 | `Server/BackEnd/BackEndMatch.cs:243-245` | `JoinGameServer`가 **실패**했는데 `isServerConnected = true`로 설정한다. 이 값을 읽는 코드는 없어(`ClientInputManager`의 사용처는 주석) 동작 영향은 없었고, `false`로 바로잡았다. 접속 실패 시 인게임 상태와 룸 토큰을 설정하지 않고 `MainMenuManager.MatchFailCallback`으로 매칭 화면을 처음 상태로 되돌린다(서버 호출 없음). 재접속(`ProcessReconnect`)도 실패하면 `ProcessReconnectFail`이 연결되지 않은 상태로 두고 매칭 화면을 되돌린다. 재접속 버튼이 `ClickPlay`도 함께 불러 새 매칭을 신청하면서 `isConnectInGameServer`를 끄던 것을 막고, 재접속 성공 때 이 값을 켠다(꺼져 있으면 `SendDataToInGame`이 보내지 않는다). 재접속 요청 뒤 15초(`RECONNECT_TIMEOUT`) 동안 응답이 없으면 서버 연결을 끊고 같은 실패 처리를 한다 | 재확인 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-023 | `Gamemanager.cs` (`AddBlockObj`) | null 체크가 반대로 되어 있어서(`!= null`일 때만 대입) 팀 블록이 등록되지 않았다. 등록된 블록이 없을 때 등록하도록 고쳤다 | 재확인 | 수정됨 |
| KI-024 | `Gamemanager.cs:155-175` | 중복 인스턴스를 `Destroy`한 뒤 `return`하지 않아서 중복 인스턴스도 `Awake`의 나머지(코루틴 필드 설정, `DontDestroyOnLoad`)를 실행한다. `Destroy`는 프레임 끝에 처리되므로 중복 오브젝트는 결국 사라지고, 그 사이에 하는 일은 자기 필드 설정뿐이라 현재 영향은 작다. `Gamemanager`는 LoginScene과 GameScene에 모두 배치되어 있다 | 분석 + 씬 배치 재확인 | 미수정 |
| KI-025 | `Gamemanager.cs:140`, `:462` | `SearchObjectType`이 항상 null을 반환한다. `GetTeams`가 `GetComponent<GameObject>()`를 호출한다 | 분석 | 미수정 |
| KI-026 | `CharacterControllSystem/PlayerController.cs:1548-1560` | `Slow`의 `while (duringTime > time)`이 처음부터 거짓이라 슬로우가 즉시 해제된다. 호출 경로는 `Hit`의 `ItemCode.SpiderBomb` 분기(:268)뿐인데, 현재 거미줄 폭탄은 블럭만 고정하고 플레이어를 히트 스캔하지 않아 실행되지 않는다. 조건을 바로잡았다(2026-12-23). 호출 경로가 없어 플레이로는 확인하지 못했다 | 재확인(2026-12-19 호출 경로 확인) | 수정됨 |
| KI-027 | `CharacterControllSystem/PlayerController.cs:57` | `IsDown`이 반대로 되어 있었다(Down 상태가 **아닐 때** true). Down 상태일 때 true가 되도록 고쳤다. 현재 이 프로퍼티를 읽는 곳은 없다 | 재확인(2026-12-21 참조 없음 확인) | 수정됨 |
| KI-028 | `CharacterControllSystem/PlayerController.cs:975-1000, 1574, 1591-1597` | `KnockBackStart`가 매 프레임 `StartPos`를 더한다. `isBind`를 설정하는 곳이 없다. `DotDamaged`가 `Damage/(time*deltaTime)`로 계산한다. 현재 `KnockBack`과 `GetDotDamaged`를 호출하는 곳이 없어 실행되지 않는다. 2026-12-23에 `StartPos` 누적과 도트 피해 계산을 고쳤다(호출 경로가 없어 플레이로는 확인하지 못함). `isBind`는 그대로다 | 분석 + 2026-12-19 호출자 확인 | 일부 수정 |
| KI-029 | `CharacterControllSystem/State/Character_ItemUse.cs:38,65` | 진입할 때는 `"IsItemUse"`, 나갈 때는 `"ItemUse"` 애니메이터 파라미터를 써서 이름이 달랐다. `BasicMoving.controller`에는 `IsItemUse`만 있어서 사용 모션이 꺼지지 않았다. 나갈 때도 `"IsItemUse"`를 끄도록 고쳤다 | 분석 | 수정됨 |
| KI-030 | `CharacterControllSystem/State/Character_ItemUse.cs:50,57` | `ItemData`를 두 번 보내고, 첫 번째는 `curTeam`이 설정되기 전에 보낸다. 현재는 `Gamemanager.isOnline`이 두 씬 모두 0이고 켜는 코드가 없어서 송신되지 않는다. 켜면 수신 측 `WorldManager.OnRecieve`의 `ItemData` case가 씬에서 비어 있는 `WorldManager.player`를 써서 NRE가 나고, 이미 `ImmediateUseItem`으로 처리된 사용이 한 번 더 일어난다. `DataTypes.ItemData`(2)는 `Protocol.Type.PlayerRotate`(2)와 번호가 같다 | 분석 | 미수정 |
| KI-031 | `ItemSystem/ItemSystem.cs:118` | `RandomItemSelect()`가 테스트용으로 고정된 아이템만 반환하고, 무작위 범위를 `ItemList.Count`로 잡았다 | 재확인 | 수정됨: `ItemBase` 전체에서 무작위 선택 |
| KI-032 | `ItemSystem/ItemSystem.cs:6-28` | `ItemCode`에 `StaminaDrink`, `WhippingMachine`, `MinimalRazer`가 없다. 세 아이템을 구현하고 GameScene의 지급 목록에 등록했다(2026-12-23) | 분석 | 수정됨 (feat/dog-lizard-player) |
| KI-033 | `PuzzleSystem/BlockManager.cs:121` | 호스트가 맵 ID를 하나로 고정했다(5번 테스트 맵, 이후 1번). 1~4번 맵을 다시 배치한 뒤 네 맵 중 무작위 선택으로 되돌렸다(맵 배치는 2026-12-29에 이전 배치에서 블록을 약 30% 줄인 것으로 바꿨다) | 재확인 | 수정함 (2026-12-29) |
| KI-034 | `PuzzleSystem/BlockManager.cs:144` vs `:477` | `PlaceBlocks`는 type 2~4를, `LoadAndPlaceBlocks`는 type 5~7을 회전시킨다. 두 경로가 다르게 동작한다 | 분석 | 미수정 |
| KI-035 | `PuzzleSystem/MapManager.cs:99,115` | 내보내기는 `Map{index+1}`, 로드는 `Map{i}`로 번호 체계가 다르다 | 분석 | 미수정 |
| KI-036 | `ItemSystem/Items.cs` (`OnEnable`, `ItemUse`) | `StopCoroutine(Method())`에 새 열거자를 넘겨서 코루틴이 멈추지 않는다. `BlockObject.cs`는 코루틴 핸들로 정지하도록 수정했다. `Items.cs`는 `OnEnable`이 저장한 것과 다른 열거자를 시작해 `ItemUse`의 `StopCoroutine(ItemAction)`이 아무것도 멈추지 않는데, 아이템 동작이 이 상태에 기대고 있다(시작만 고치면 `ItemUse`가 실행 중인 동작을 멈추고 다시 시작하지 않는다). `ItemEnd`는 `StopAllCoroutines`로 정리한다 | 분석 | 일부 수정 |
| KI-037 | `Server/World/WorldManager.cs:513` | 아이템 사용을 처리할 때 보낸 플레이어가 아니라 Inspector 필드 `player`를 사용한다 | 분석 | 미수정 |
| KI-038 | `Server/World/WorldManager.cs:365-522` | 모든 메시지를 `Protocol`과 `DataScripts` 두 형식으로 파싱하고, 두 enum의 번호가 겹쳐서 한 메시지가 양쪽 `switch`에서 모두 처리될 수 있다. 예: `DataScripts.BlockData`(3)를 보내면 비호스트에서 `Protocol.Type.PlayerAttack`(3)으로도 처리된다(모르는 세션은 `GetPlayer`로 무시하므로 예외는 나지 않는다). 블록 이동 송신은 `BlockMoveMessage`로 옮겨 지금은 `BlockData`를 보내는 곳이 없다. 한쪽 `default`가 항상 실행되어 메시지마다 남던 "Unknown protocol/datascript type" 로그는 제거했다 | 분석 | 미수정(블록 송신만 우회) |
| KI-039 | `ZooFight-Project/Assets/BackendMapData.cs` (Assets 루트) | MonoBehaviour인 `MapGameData`를 `new`로 생성한다(`:26`). 데이터를 `[0]`이 아니라 `[1..4]` 행에서 읽는다(`:100-103`) | 분석 | 미수정 |
| KI-040 | `Server/UI&ServerTest/Login/FindID.cs`, `FindPW.cs`, LoginScene `FindPWPopup` | 아이디 찾기는 `OnClickFindID`가 `FindCustomID`를 부르지 않아 "메일 발송 중"에서 멈추고 버튼이 꺼진 채 남았다. 비밀번호 찾기는 버튼의 연결 대상이 비어 있어 눌러도 반응이 없었다. 각각 호출을 추가하고 버튼을 `FindPW.OnClickFindPW`에 연결했다 | 재확인 | 수정함 (2026-12-29) |
| KI-041 | `Server/UI&ServerTest/Login/Login.cs:52-61` | `GetMatchList` 콜백 람다가 자기 매개변수만 다시 대입해서 아무 동작도 하지 않는다. 응답을 기다리지 않고 씬을 전환한다 | 분석 | 미수정 |
| KI-042 | `ItemSystem/Item/Item_Bomb.cs:192` | 레이어 인덱스를 `LayerMask.GetMask` 비트마스크와 직접 비교한다. 이름도 `"Ground"`인데 실제 레이어는 소문자 `ground`라 비교를 고쳐도 0이다 | 분석 | 미수정 |
| KI-043 | `EssentialScript/ObjectPoolingManager.cs:46-53,78-81,190-193` | 중복 인스턴스를 파괴한 뒤에도 실행을 계속한다. null 체크 전에 `prefab.name`에 접근한다. `_rtnTime` 매개변수를 무시한다 | 분석 | 미수정 |
| KI-044 | `PuzzleSystem/SpawnItem.cs:52,83` | 루프마다 `FindObjectsOfType<GameObject>()`를 호출한다. `Random.Range(1, spawnItems.Count)`로 다른 배열의 길이를 써서 인덱싱한다 | 분석 | 미수정 |
| KI-045 | `SoundSystems/AudioManager.cs:98,110,124` | 효과음 범위 검사를 `sfxUI.Length`로 한다. `PlayItemUseEffect`가 `sfxBasic`을 재생한다. 각 배열의 길이로 검사하고 맞는 배열을 재생하게 고쳤다(2026-12-23) | 분석 | 수정됨 |
| KI-046 | `EffectSystem/EffectManager.cs:31-33, 60-66`, `EffectSystem/EffectPool.cs:179-212` | 이전에는 static `EffectSetting.keys.Add`를 비우지 않아 `Awake` 재실행 시 중복 키 예외 위험이 있었다. 현재 `Add` 코드가 주석 처리되어 예외는 나지 않는 대신 `EffectSetting.keys`는 항상 비어 있다. 이 값을 읽는 `EffectPool`의 옛 메서드(`GetClones`, `CreateClones(EffectCode)`, `CloneEffectPlay`)는 호출하는 곳이 없다. 다시 쓰려면 `keys`를 채우는 코드부터 필요하다(`GetClones`, `CloneEffectPlay`는 인덱서로 읽어 `KeyNotFoundException`이 난다) | 재확인(2026-12-19) | 미수정 |
| KI-047 | `UISystems/Graphics/GraphicManager.cs` (`LoadSettings`) | `Brightness`를 저장만 하고 불러오지 않았다. 시작할 때 불러와 적용한다. 이후 밝기는 검은 덮개 대신 노출값으로 바꾸고 `BrightnessExposure`에 저장한다(저장값이 없으면 원래 밝기). 저장된 해상도 번호가 목록을 벗어나면(모니터 변경) `ApplyResolution`에서 범위 초과 예외가 나던 것도 가장 높은 해상도를 쓰게 고쳤다 | 재확인 | 수정됨 |
| KI-048 | `UISystems/StyledText.cs:28-29` | 런타임에 `fontSharedMaterial`을 수정해서 같은 머티리얼을 쓰는 모든 텍스트와 에셋 원본이 바뀐다 . 2026-12-24에 스타일 에셋 값을 확인한 결과, 외곽선 색이나 두께가 기본값과 다르면 TMP가 먼저 머티리얼 복사본을 만들어 공유 머티리얼은 바뀌지 않는다. 기본값과 같은 스타일은 `ConnectionStatus` 하나이고 0을 쓰므로 지금은 영향이 거의 없다. 폰트를 하나로 합치면서 이 글자의 머티리얼 복사본(`fontMaterial`)만 바꾸게 고쳤다 | 재확인 | 수정함 (2026-12-29) |
| KI-049 | `EssentialScript/ClientInputSystem/KeySettingDecoder.cs:30` | `SavedCodeDecode`가 매개변수 `ints`를 무시한다(미완성) | 분석 | 미수정 |
| KI-077 | `Server/UI&ServerTest/MainMenu/MainMenuManager.cs` (`MatchRequestCallback`), `Server/BackEnd/BackEndMatch.cs` (`ProcessMatchMakingResponse`) | 매칭 실패(매치 타입·모드 오류, 잘못된 요청 등)와 매칭 취소 응답에서 쓰는 `MatchRequestCallback(false)`가 화면만 되돌리고 `_isMatchmaking`을 초기화하지 않는다. 버튼은 "플레이"로 보이지만 다음 클릭이 `StopMatchmaking`으로 처리되어, 다시 매칭하려면 두 번 눌러야 한다. 실패·취소 응답에서 `ResetMatchmakingState`로 타이머, 로딩 UI, `_isMatchmaking`/`_isMatchDone`까지 초기화하도록 고쳤다(서버 호출 없음) | 분석 | 수정됨 |
| KI-078 | `09.Models/Character/Player/cat/CatPlayer.prefab`, `Lizzard(org)` 프리팹, `Server/World/WorldManager.cs` (`SetPlayerInfo`, `ProcessPlayerData`) | 로비 `CharacterSwitcher`에서 고를 수 있는 1번·2번 캐릭터 프리팹이 미완성이다. `CatPlayer`는 Rigidbody와 몸 Collider가 없고 `grabPoint`/`TargetCamera`/`ItemPoint` 연결이 비어 있으며 `groundMask` 0, `BaseSpeedRate` 0, `MaxHP`/`MaxSP`/`MotionSpeed` 0이다(옛 `PlayerController` 필드로 직렬화되어 있다). `Lizzard(org)`는 `PlayerController`와 `Player`가 없다. 생성하면 이동 불가, 벽 통과, 점프·잡기 NRE가 난다. `WorldManager.GetPlayableModelNum`이 필수 구성(PlayerController, Player, Rigidbody, grabPoint, 몸 Collider)이 없는 프리팹을 0번 `BasicPlayer`로 대신 생성하게 했다. 2026-12-22: 강아지 `DogPlayer`, 악어(도마뱀) `LizzardPlayer`를 `BasicPlayer`의 Prefab Variant로 새로 만들어 `playerPrefeb` 1번·2번에 넣었다. 미완성 `CatPlayer`와 `Lizzard(org)`는 씬에서 빠졌고 프리팹 파일은 그대로 남아 있다 | 분석 | 수정됨 |
| KI-079 | `UISystems/GameScene/MinimapViewport.cs`, `MiinimapUI.cs`, GameScene 미니맵 카메라 | 미니맵이 16:9 렌더 텍스처(1920×1080)를 2:1 `RawImage`(500×250)에 늘려 찌그러졌고, `MiinimapUI.AdjustMinimapUI`가 화면 픽셀×0.2로 Mask 영역을 바꿔 고정 크기 맵 이미지가 잘리고 해상도마다 크기가 달라졌다. 카메라 범위(81.8×46)도 맵(60×40)과 맞지 않았다. 내 캐릭터 표시가 없었고, 시점 상자는 플레이어와 무관하게 화살표 키·화면 끝 마우스로 움직이는 `Minimap Main Camera`의 화면이었다. `MinimapViewport`가 카메라를 맵 영역에 고정하고, 맵 비율 이미지와 그 픽셀 크기의 텍스처를 만들고, 내 위치·방향 마커와 게임 카메라 시야를 그리도록 바꿨다. `AdjustMinimapUI` 호출은 멈췄다. 씬 `Main Camera`가 플레이어 카메라에 가려진 채 매 프레임 렌더링되고 `CameraMovement`가 입력을 읽는 문제는 남아 있다 | 분석 | 일부 수정 |
| KI-080 | `Server/BackEnd/BackEndInGame.cs` (`commanderSessions`), `Server/World/WorldManager.cs` (`SetPlayerInfo`) | **수정됨.** 지시자 역할을 게임 씬 전환 직전에 한 번만 보내고 메모리에만 두어서, 앱을 다시 켜고 재접속하면 지시자에게도 캐릭터가 생기고 다른 클라이언트와 화면이 달라졌다. 탈주 시 역할 변경도 없었다. 호스트가 재접속·호스트 변경 시 역할을 다시 보내고, 팀에 접속한 수행자가 없으면 지시자를 수행자로 바꾸도록 했다(ARCHITECTURE.md 6-7) | 분석 | 수정됨 |
| KI-082 | `MainMenuScene` `CharacterSwitcher.characterPrefabs`, `GameScene` `WorldManager.playerPrefeb` | 메뉴의 캐릭터 순서(0 고양이, 1 강아지, 2 도마뱀)와 게임 씬 프리팹 순서가 맞지 않아 강아지나 도마뱀을 골라도 고양이가 나왔다. 2026-12-22: 게임 씬을 0 `BasicPlayer`, 1 `DogPlayer`, 2 `LizzardPlayer`로 맞췄다(저장된 `character` 값의 의미는 그대로다). 프로필 이미지(`modelImages`)도 같은 순서다. 메뉴 2번도 여러 동물 파츠가 섞인 `Lizzard(org)` 대신 도마뱀 전용 `Lizzard_V2`로 바꿨다. 메뉴는 저장된 캐릭터를 불러오면 화면에도 그 캐릭터를 보여 주고(전에는 번호만 바뀌어 보이는 것과 다른 캐릭터가 저장될 수 있었다), 게임의 상태 창은 상대 모델이 도착해도 나와 같은 팀 수행자의 캐릭터만 보여 준다(`GameSceneManager.SetTeamStatUI`). 남은 차이: 도마뱀 모델은 갈색인데 프로필 이미지는 연두색이다 | 분석 | 일부 수정 |
| KI-083 | `04.Animation/Player/Animator Controller/BasicMoving.controller`, `PlayerController.cs`, `CharacterAnimate/Anim_Character.cs` | 코드가 정의되지 않은 파라미터를 쓴다: `Recovery`, `HammerSmash`, `ItemUseCancel`, `ItemReady`, `isReady`(`IdleController`, 씬에 없음). `Action Layer`와 `ItemUse Layer`는 가중치 0이고 코드가 올리지 않아 `Attacking`·`Damaged`·`Grappling`·`ItemPicking` 전이와 `IsItemUse`(KI-029)는 효과가 없다. `Win` 상태의 원본 클립(guid `bb46a172e7a06dd45a18296327d25dcc`)이 프로젝트에 없어 T자 자세가 되던 것은 `FIxedClips/Waving`(승리)과 `FIxedClips/Running Tired`(패배)로 채우고, 팀에 따라 나눠 재생하게 고쳤다. 애니메이션 이벤트는 어느 클립에도 없어 아이템 타이밍은 모두 코드 상수다 | 재확인 | 일부 수정(승패 모션) |
| KI-090 | `Server/Player.cs` (`Initialize`), `CharacterControllSystem/PlayerController.cs` (`myTeam`) | **수정됨.** `CharacterInitalize`를 부르는 곳이 없어 매치에서 모든 캐릭터의 `myTeam`이 프리팹 값 `RedTeam`으로 남았다. 그래서 적 팀만 맞히는 아이템이 상대를 적으로 보지 않았고, 블루팀은 블록 고정과 블록 교환의 팀 판정이 뒤바뀌었다. `Player.Initialize`가 세션의 매치 팀을 `myTeam`에 넣도록 고쳤다. `CharacterInitalize`는 여전히 호출되지 않는다 | 분석 | 수정됨 |
| KI-091 | `03.Prefab/Item/CompletionItems/Item_Bomb.prefab` | 폭탄의 `SphereCollider`가 물리 충돌을 해서, 폭탄을 들면 바닥이나 캐릭터 몸과 겹쳐 캐릭터가 맵 밖으로 튕겨 나갈 수 있었다. 트리거로 바꿨다(이동은 경로로, 명중은 범위 스캔으로 처리하므로 충돌은 쓰지 않는다) | 재확인 | 수정됨 |
| KI-084 | `PlayerController.cs` (`GetDamaged`, `Stun`), `BasicMoving.controller` | 기획서 FSM(대기/공격/피격/기절)의 피격 모션과 기절 모션이 없다. 맞으면 모션 없이 체력만 줄고, 기절은 머리 위 별(KI-002)만 보이고 이동만 막힌다(`Stun` 상태의 모션은 쓰러짐에 쓰인다). 2026-12-23에 피격(`HitHeavy`, `Hit`)과 기절(`Dizzy`) 모션을 상체 레이어에 넣고, 체력 0이면 쓰러졌다가 회복하게 했다 | 재확인 | 수정됨 |
| KI-085 | `ItemSystem/Item/*.cs`, `03.Prefab/Item/CompletionItems` | 손에 든 아이템: 아이템별 쥐는 자세(`Items.holdPosition`/`holdEuler`)를 드링크 2종에만 넣었다(2026-12-22, 거꾸로 들리던 병을 바로 세움). 2026-12-23에 폭탄 3종도 바로 세웠고, 아이콘과 다르던 모델 4개(GuardDrink=Vita600, PowerDrink=AutoMaticD, Bomb=Candy Bomb, InkBomb=Honey Bomb)를 맞췄다. 같은 날 망치(머리가 바닥에 묻히고, 내리찍는 순간 머리가 위로 올라감)와 두루마리 2종(가로로 놓임)의 자세를 고치고, 준비만 해도 손에서 재생되던 CurseScroll 이펙트는 사용할 때만 켜지게 했다. Bomb(Candy Bomb)·InkBomb(Honey Bomb)·SpiderBomb(Ice Bomb) 모델이 캐릭터 몸통만큼 큰 것은 의도한 크기다(2026-12-24 확정). Drink·Scroll은 효과 시간(Value1/Value2) 동안 손에 남아 있고 그동안 새 아이템을 받지 못하는 것은 의도한 동작이다(2026-12-24 확정) | 재확인 | 수정됨 |
| KI-086 | `ItemSystem/Item/Item_BlockChangeScroll.cs:72,139,149`, `Item_BananaTrap.cs:196` | BlockChangeScroll은 `effectPool`과 `myEffect`를 null 확인 없이 쓴다. 이펙트가 없으면 `ItemUse` 중 NRE로 `ItemUseEnd`에 닿지 못해 ItemUse 상태에 남는다. BananaTrap 이펙트는 덫이 아니라 던진 사람의 `StunEffectPoint`(머리 위)에 붙는다(지금은 이펙트가 풀에 없어 드러나지 않음, KI-002). 2026-12-23에 null 확인을 넣고 바나나 이펙트는 밟힌 자리에서 재생하게 고쳤다 | 분석 | 수정됨 |
| KI-087 | `SoundSystems/AudioManager.cs:135` (`GetClipForScene`) | GameScene 시작 때마다(`AudioManager.Start`, `GameSceneManager.SetGameTimer` → `PlayBackgroundMusic`) NRE가 난다. 배경음이 재생되지 않는다. NRE는 없앴다(2026-12-23). LoginScene을 거치지 않고 시작하면 클립이 없어 소리는 나지 않는다 | 재확인 | 일부 수정 |
| KI-089 | `PlayerController.cs` (`CharacterJump`, `JumpEnd`), `ItemSystem/Items.cs` (`Initate`), `Item/Item_Bomb.cs` | **수정됨.** 점프 모션이 재생되지 않았다(`Jump`/`IsJump`를 켜는 코드가 없음). 손에 든 아이템 방향이 지급 순간 캐릭터가 보던 방향에 따라 달랐다(풀에서 월드 회전 identity로 꺼냄). Bomb은 중력 없는 일반 Rigidbody라 손에서 밀려나 계속 흘러가 손에 보이지 않았다. 점프 모션 재생, 준비 때 `ItemPoint` 기준 회전 0, 손에 든 동안 Bomb Kinematic으로 고쳤다 | 재확인 | 수정됨 |
| KI-092 | `GameScene` `MatchingImages/UserImages`, `ResultUI`, `MainMenuScene` `Loading UI Canvas`, `CameraSystem/CameraSwitch.cs` | 16:9가 아닌 화면에서 UI 배치가 틀어졌다. 매칭 카드는 21:9에서 겹치고 4:3에서 어긋났고, 결과창은 왼쪽 위 기준이라 21:9에서 왼쪽으로 치우쳤다(둘 다 화면 가운데 기준으로 변경). 로딩 화면은 크기 조절이 없고 배경 그림이 찌그러졌다(1920×1080 `Expand`, `AspectRatioFitter`로 비율 유지). 메인 메뉴는 좁은 화면에서 캐릭터가 화살표와 어긋나고 잘렸다(`CameraSwitch`가 가로 시야를 유지). 남은 것: `LoginScene` `Settings Canvas/Menu`는 화면을 다 채우지 못하고 ESC 안내가 화면 밖에 있지만, 꺼진 채 켜는 코드가 없는 미사용 UI다 | 재확인 | 수정됨 |
| KI-093 | `Server/BackEnd/BackEndInGame.cs` (`SendRoleAssign`) | 샌드박스 모드에서 빈자리를 채운 AI가 지시자로 뽑혀, 그 팀에 사람 지시자가 없었다. AI를 지시자 후보와 사람 수에서 뺐다 | 재확인 | 수정됨 (63bf02d5) |
| KI-094 | `GameScene`의 `/Red`, `/Blue` | **수정됨.** 맵이 만드는 팀 블록과 같은 자리에 보이지 않는 `BlockObject`가 씬에 남아 있어(BlockId -1), 걸어서 팀 블록을 밀면 두 블록이 번갈아 밀려 속도가 절반(약 0.5 m/s)이었다. 사람과 AI 모두 해당했다. 씬에서 두 블록을 지웠다(2026-12-28). AI 3명 시험 경기의 승리 시각이 71초에서 53초로 빨라졌다 | 재확인 | 수정됨 |
| KI-095 | `UISystems/LoadResultUI.cs` (`LoadUserName`) | 무승부 이름 표시가 `m_draws[i + 3]`으로 3:3만 가정한다. 인원이 6명보다 적은 팀전이 시간 초과로 비기면 `ArgumentOutOfRangeException`이 나서 `MatchGameOver`의 남은 처리(`RemoveAISessionInGameResult`)가 실행되지 않는다. 2명 시험 경기에서 발생을 확인했다 실제 팀으로 나눠 무승부 화면의 왼쪽(블루)과 오른쪽(레드)에 이름을 넣고, 남는 칸은 비우게 고쳤다. 6명일 때도 목록 순서로 넣어 반대 팀에 이름이 나올 수 있었다. | 재확인 | 수정함 (2026-12-29) |
| KI-096 | `EssentialScript/ClientInputSystem/KeySetting.cs`, `UISystems/KeyController.cs` | 예전 버전이 저장한 키 설정에서 달리기가 잡기와 같은 `Mouse1`이면 그대로 불러와 Shift로 달릴 수 없었다. 불러올 때 겹친 키를 기본 키로 되돌린다 | 재확인 | 수정됨 |
| KI-097 | `CharacterControllSystem/PlayerController.cs` (`UpdateMoveAnimation`), `BattleSystems/Decision/VictoryDecision.cs` | 달리며 블록을 밀면 `Running` 상태에 미는 모션이 없어 그냥 달리는 모습이었다(사람과 AI 공통). 무승부에는 테두리 이펙트를 켜는 코드가 없었다 | 재확인 | 수정됨 |
| KI-098 | `UISystems/KeyController.cs` (`Update`, `ConfirmDuplicateKey`) | 겹친 키 경고가 떠도 키 입력 대기가 끝나지 않는다. 확인 버튼을 누르는 좌클릭이 다시 새 키로 잡혀, 고른 동작에 `Mouse0`이 들어가고 공격 키가 비워질 수 있다 확인 창이 떠 있는 동안 키 입력을 받지 않게 KI-103에서 함께 고쳤다. | 분석 | 수정함 (2026-12-29) |
| KI-099 | `GameScene` `Eff Camera` | **수정됨.** 승패 테두리 이펙트(`Eff Canvas (1)`)는 `Eff Camera` 앞 90에 놓이는 폭 2560의 판인데, 카메라가 z=97이라 판이 맵 가운데(z=7)를 지나갔다. 레이어를 가리지 않는 캐릭터 카메라에 옆모습이 붉은 줄로 보였다. `Eff Camera`를 z=-5000으로 옮겨 다른 카메라의 시야(1000) 밖에 두었다. 폭탄(`Item_Bomb`)도 `Effect` 레이어라 캐릭터 카메라에서 레이어를 빼는 방법은 쓰지 않는다 | 재확인 | 수정됨 |
| KI-100 | `SandboxAIMap.cs`, `SandboxAIPlayer.cs` | **수정됨.** 막는 줄이 많은 맵에서 AI가 멈췄다. 바깥벽(고정된 Rigidbody가 있음)을 장애물에서 빼서 맵 밖으로 돌아가려 했고, 벽 앞에 팀 블록을 붙여 막는 블록을 밀 자리를 스스로 없앴고, 멀리 돌아가는 동안 운반 담당과 치울 블록이 계속 바뀌었다. 생성 직후에는 원점 쪽으로 끌려가 시작 지점을 벗어났다 | 재확인 | 수정됨 |
| KI-101 | `PlayerController.cs` `NetworkMove` | 다른 사람의 캐릭터는 첫 위치 메시지를 받기 전까지 `curNetPos`의 초기값 `(0,0,0)` 쪽으로 끌려간다. AI는 KI-100에서 고쳤고 사람 캐릭터는 그대로다 `Player.Initialize`에서 생성된 위치와 방향을 `curNetPos`, `curNetRot`의 처음 값으로 넣어 고쳤다. | 분석 | 수정함 (2026-12-29) |
| KI-102 | `PlayerController.cs` (`BasicMove`, `LimitWalk`) | 밀리지 않는 블록 두 개의 틈이나 블록과 벽 사이로 파고들면 캐릭터가 점점 위로 올라갔다. 막혔는데도 이동 거리만큼 몸을 밀어 넣어, 물리 겹침 해소가 위로 밀어 올린 것이다. 이제 벽과 블록 앞에서 멈추고 면을 따라 미끄러진다 | 재현 | 수정함 (2026-12-29) |
| KI-103 | `UISystems/MenuUI.cs`, `SettingsController.cs`, `KeyController.cs`, `Graphics/GraphicManager.cs`, `SoundSystems/AudioManager.cs`, LoginScene `Settings Canvas` | 환경설정 문제 7건을 고쳤다. 게임 중 ESC 메뉴가 꺼진 채 투명도만 바뀌어 열리지 않던 것(설정 창도 게임 UI 아래에 그려졌다), 키 버튼이 `KeyAction` 순서와 어긋나 다른 키를 바꾸던 것, 중복 키를 고르면 답할 버튼 없이 입력 대기가 남던 것, 전체 음량이 두 번 곱해지던 것, `ResolutionManager`가 가장 낮은 해상도를 적용할 수 있던 것(컴포넌트를 껐다), 전체 화면에서 효과 없는 해상도를 고를 수 있던 것, 키 입력을 ESC로 취소하면 설정 창까지 닫히던 것 | 재현(해상도 적용과 ESC 취소는 분석) | 수정함 (2026-12-29) |
| KI-104 | `KeySetting.cs` (`Discard`, `Map`, `Menu`) | 설정에서 메뉴 키를 바꿀 수 있지만 ESC로 고정돼 있어 적용되지 않는다. 미니맵 키는 `MiinimapUI`가 읽는다. 아이템 버림 키는 읽는 코드가 없던 것을 `PlayerController.DiscardItem`에 연결했다(2026-12-30, 버린 아이템은 바로 사라진다. 플레이 확인 필요) | 분석 | 일부 수정 |
| KI-105 | `TextMesh Pro/Fonts/SDSwaggerTTF SD` | 로그인 씬의 안내 문구 절반가량과, 메인 메뉴·매칭·결과 화면의 닉네임이 □로 깨져 나왔다. 폰트 아틀라스 한 장이 가득 차 새 글자를 넣지 못한 것이다. 폰트의 `Multi Atlas Textures`를 켜서 모자라면 한 장을 더 만들게 고쳤다. 이후 `SDSwaggerTTF.ttf`로 만든 복제 폰트를 `SDSwaggerTTF SD` 하나로 합치고, 화면에 쓰는 글자를 미리 넣었다 | 재확인 | 수정함 (2026-12-29) |
| KI-106 | `CharacterSwitcher.cs` (MainMenuScene) | 캐릭터를 바꾸면 다음 캐릭터가 화면에서 사라지고, 고양이가 아니면 T포즈였다. 강아지 프리팹의 `PlayerController`가 받은 위치가 없어 `(0,0,0)`으로 끌고 갔고, 그다음 캐릭터도 그 자리에 생겼다. 강아지와 도마뱀 모델에는 `Animator`가 없었다. 항상 씬에 놓인 자리에 만들고, 게임용 스크립트를 끄고, 고양이의 컨트롤러로 `Happy Idle`을 재생한다 | 재현 | 수정함 (2026-12-29) |
| KI-107 | `BackEndMatchManager.cs` (`OnMatchResult`), `BackEndInGame.cs` | 게임이 끝나기 전에 서버가 매치를 끝내면(사용자 로그: 남은 시간 456초에 `Exception` 응답) 결과 화면 없이 메인 메뉴로 나갔다. 이제 `ProcessMatchResult`가 결과 화면(골 판정이 없으면 무승부)을 보여 주고 나가기 버튼으로 나간다. **콘솔의 매치 제한 시간이 게임 시간(대기 10초 + 카운트 10초 + 600초)보다 짧으면 게임이 중간에 끝나는 것은 그대로다.** 콘솔 설정 확인이 필요하다 | 로그, 재현 | 코드 수정함, 콘솔 확인 필요 (2026-12-29) |
| KI-108 | `ItemSystem/Items.cs`와 파생 클래스 | 매개변수 없는 생성자가 없어 필드 초기값(`= new ...`, `= delegate { }`)이 실행되지 않는다. 직렬화되지 않는 참조 필드는 처음에 `null`이므로 쓰기 전에 만들어야 한다 | 재현 | 미수정(주의) |
| KI-109 | GameScene `Main Camera` (`AudioListener`) | 매칭 후 GameScene으로 넘어가면 소리가 전혀 나지 않았다. 씬의 `AudioListener`가 꺼져 있고 캐릭터 프리팹에도 없어 듣는 쪽이 하나도 없었다(사용자 로그: `There are no audio listeners in the scene`이 게임 내내 반복). 씬의 `AudioListener`를 켰다. 배경음과 효과음은 모두 2D라 위치는 상관없다 | 로그, 재현 | 수정함 (2026-12-29) |
| KI-110 | `MainMenuScene` 조명, `09.Models/Character/Player/Dog/PuppyHead.mat` | 메뉴에서 캐릭터 얼굴이 까맣게 나왔다(강아지는 얼굴 전체). 주 조명이 캐릭터 뒤에서 비추고, 씬의 환경광이 0이며, 캐릭터 전용 조명 `(3)`은 레이어 3만 비추는데 캐릭터는 레이어 0이었다. 강아지 머리 머티리얼만 `Use Additional Lights`도 꺼져 있다. `CharacterDisplayLight`로 캐릭터만 따로 비추게 했다. `PuppyHead.mat` 에셋은 그대로라 게임 씬에서는 추가 조명을 받지 않는다 | 재현 | 수정함 (2026-12-29) |
| KI-114 | `CharacterControllSystem/CharacterDisplayLight.cs` (`Apply`) | 메인 메뉴에 있는 동안 `Property offset falls outside of range for type in GetPropertyData.`가 계속 쌓여 `Editor.log`가 12.5GB까지 커졌다. `lightProbeUsage`가 `CustomProvided`인 렌더러의 `MaterialPropertyBlock`에 그늘 값(SH)과 셰이더 값(`_IndirectLightStrength` 등)을 함께 넣으면, 렌더러마다 한 번 그릴 때 14건이 난다. 같은 메시지의 Unity 버그(UUM-74614)가 2022.3.40f1에서 수정됐다. `lightProbeUsage`를 `Off`로 바꿨고, 임시 프로젝트에서 캐릭터 3종 모두 메시지 0건이고 화면이 같은 것을 확인했다. `CustomProvided`로 되돌리지 않는다 | 로그, 재현 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-115 | `UISystems/MenuUI.cs` (`ClickQuit`), `Server/World/WorldManager.cs` (`OnGameResult`) | 게임 중 메뉴에서 나가기를 누르면 게임 서버에서만 나가고 게임 화면에 그대로 남았다. `OnGameResult`는 이미 메인 메뉴 씬일 때만 상태를 바꾼다. 게임 중 연결이 끊긴 경우에도 메인 메뉴로 갈 수 없어 재접속 버튼을 쓸 수 없었다. 나가기가 `ChangeState(Result)`로 메인 메뉴까지 가게 했다(싱글 테스트 모드는 이전과 같다). 게임 중 내 연결이 끊기면 안내를 3초 보여 주고 자동으로 메인 메뉴로 나간다(`ProcessDisconnectInGame`) | 분석 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-116 | `BackEndMatchManager.cs` (`IsMatchGameActivate`) | 진행 중인 경기가 있는지 메인 메뉴에 들어올 때 한 번만 묻고, 통신 실패도 "경기 없음"으로 처리했다. 인터넷이 끊긴 채 메뉴로 돌아오면 다시 연결돼도 재접속 버튼이 나오지 않는다. 통신 실패나 서버 오류면 5초마다 다시 묻게 했다. 앱을 다시 켠 뒤 첫 메뉴 진입에서 재접속 버튼이 나오지 않는 것(`isFirstEnter`)은 그대로다 | 분석 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-117 | `Server/UI&ServerTest/Login/RegisterAccount.cs` (`CustomSignUp`) | 회원가입에서 계정은 만들어졌는데 이메일 등록이 실패하면 이유를 알려 주지 않고 "계정 생성중입니다"에 멈췄다. 다시 누르면 "이미 존재하는 아이디"가 나와 닉네임과 게임 정보(`USER_DATA`)가 없는 계정이 남는다. 이유를 보여 주고 같은 버튼으로 이메일부터 이어서 하게 했다 | 분석 (2026-12-30) | 수정함 (2026-12-30, 플레이 확인 필요) |
| KI-118 | `Server/UI&ServerTest/Login/Login.cs` (`ResponseToLogin`) | 가입을 끝내지 않고 나가 닉네임이 없는 계정으로 로그인하면 `["nickname"].ToString()`에서 NRE가 나고, 그 뒤의 `GetMatchList`가 실행되지 않아 메인 메뉴에서 매칭할 수 없다. 유저 정보 조회가 실패했을 때의 처리도 없다. 게임 안에서 닉네임을 정하는 다른 화면은 없다. 가입할 때 닉네임 중복을 계정 생성 전에 확인하게 해(`CheckNicknameAndSignUp`) 새로 생길 가능성은 줄였다. 로그인하기 전에도 이 확인이 되는지는 뒤끝 문서에 없어 플레이 확인이 필요하다. 유저 정보 조회가 실패하면 닉네임이 있는 계정도 같은 오류가 났다. 이제 닉네임을 확인하지 못해도 매칭 목록을 불러온다. 뒤끝 매치는 닉네임이 있어야 하므로 닉네임 없는 계정은 여전히 매칭할 수 없다 | 분석 (2026-12-30) | 일부 수정 (2026-12-30, 플레이 확인 필요) |

## 3. 위험 요소 (당장 결함은 아니지만 변경 시 주의)

| ID | 위치 | 내용 | 근거 |
|---|---|---|---|
| KI-060 | `Singleton.cs` 파생 4종 | `ClientInputManager`, `AudioBootStrapper`, `EffectManager`, `GraphicManager`가 `base.Awake()`를 호출하지 않아서 등록과 중복 제거가 되지 않는다. `GraphicManager`는 DDOL을 직접 호출하므로 중복 인스턴스가 쌓일 수 있다 | 분석 |
| KI-061 | `Server/BackEnd/BackEndMatchManager.cs:114,555` | `Backend.Match.Poll()`과 호스트 로컬 큐 처리가 `Update`와 10ms 코루틴에서 이중으로 실행된다 | 재확인(두 호출 지점) |
| KI-062 | 이벤트 구독 | `+=` 후 해제하지 않는 곳: `ConnectionUI.cs:18`(static `OnConnectionStatusChanged`), `AudioManager.cs:48-50`/`GraphicManager.cs:33-35`(DDOL 객체가 씬 UI의 리스너를 가짐), 뒤끝 `Backend.Match.On*` 핸들러 전체. Gamemanager 정적 이벤트는 `delegate{}` 재대입으로 정리된다 | 분석 |
| KI-063 | `EssentialScript/ClientInputSystem/ClientInputManager.cs` | **수정됨.** `Gamemanager.Inst.currentPlayer`를 null 확인 없이 매 프레임 써서, 내 캐릭터가 지정되기 전 프레임과 캐릭터가 없는 씬에서 NRE가 났다. 승패가 정해진 뒤에도 이동·점프·잡기·아이템 키가 먹어 승패 모션인 채로 미끄러졌고, 테스트 키 Q(`ItemCreate`)는 시작 전이나 종료 후에도 아이템을 지급했다. 캐릭터가 없으면 입력을 건너뛰고, 승패가 정해지면(`IsPlayEnded`) 키를 떼는 처리와 시점 회전만 남긴다. Q는 `InGame`과 매치 없이 연 테스트 씬(`Login` 상태)에서만 지급한다. 게임 시작 전 대기 중의 이동은 막지 않았다 | 재확인 |
| KI-064 | 문자열 `Invoke` | 호스트 진행 순서를 `Invoke("Method", t)`로 제어한다(`BackEndInGame.cs:52,189,381,477`, `BackEndMatchManager.cs:537`). 메서드 이름을 바꾸면 런타임에 조용히 실패한다 | 분석 |
| KI-065 | `async void` | `BackEndServerManager.cs:51`, `MainMenuManager.cs:178,257,540`: 예외가 호출자에게 전달되지 않는다 | 분석 |
| KI-066 | 하드코딩 | `numOfClient = 2`, `GAME_TIMER = 600`, 테이블명 `USER_DATA`/`MAP_DATA_1`, 맵 크기와 팀 블록 좌표 중복, 고정 대기 시간(`Gamemanager.cs:399` 5초, `:442` 20초) | 일부 재확인 |
| KI-067 | `UISystems/Graphics/GraphicManager.cs` | **수정됨.** `user32.dll` P/Invoke에 `#if UNITY_STANDALONE_WIN` 가드가 없었다. 선언과 `SetBorderlessWindowedMode` 본문을 가드로 감쌌다. Windows 외 플랫폼에서는 테두리 없는 창 모드가 일반 창 모드로 동작한다 | 재확인 |
| KI-068 | 매 프레임 로그 | **일부 수정.** 상태 머신(`StateMachine.ChangeState`, `BaseState.Enter`/`act`), `ClientInputManager`의 "Stay"/"Down"/"Up", `PlayerController.Update`의 `transform.forward`, `Server/BackEnd/InputManager`의 이동 로그를 제거했다. 상태 전환 로그는 실제로 상태가 바뀔 때만 `Logger.Log`로 남는다. 남은 것: `EffTest.Update`(GameScene, `Logger.Log`라 에디터·개발 빌드에서만) | 분석 |
| KI-069 | `StateMachine.cs:20` | `ChangeState`에 같은 상태 검사가 없어서 같은 상태로도 Exit/Enter가 반복된다 로그는 KI-068에서 제거했지만, `Idle`/`Move`가 `MoveStateCheck`로 매 프레임 Exit/Enter를 반복하는 동작은 그대로다 | 분석 |
| KI-070 | 인코딩 | `.cs` 20개가 UTF-8이 아니다(CP949 추정). UTF-8로 가정하고 편집하면 한글이 깨진다 | 재확인 |
| KI-071 | `ZooFight-Project/UserSettings/` | `.gitignore`에 있지만 이미 추적되고 있어서 변경이 계속 `git status`에 나타난다 | 재확인 |
| KI-072 | `UISystems/Effects/ScreenEffectFitter.cs` | 파일명과 클래스명(`ScreenEffectScaler`)이 다르다. GameScene에 붙어 있다(미커밋 신규 파일) | 분석 |
| KI-073 | `10.ScriptableObject/MapObjects/MapData1-4.asset` | `MapData`가 더 이상 ScriptableObject가 아니어서 이 에셋들이 깨진 상태로 남아 있다 | 분석 |
| KI-074 | `EssentialScript/ObjectPoolingManager.cs` (`GetObject`, `InstantiatePool`) | 풀이 비어 새로 만들 때 `InstantiatePool`이 돌려준 객체는 `_parent`로 옮겨지지 않는다. 같은 아이템이 7개 이상 동시에 쓰이면 새 아이템이 `ItemPoint`(손)에 붙지 않는다. 아이템은 `ItemSystem.GiveItem`이 손으로 옮겨 막고 있다(2026-12-29 확인). 이펙트는 풀이 비면 부모에 붙지 않고, 켜는 처리가 없는 호출에서는 꺼진 채로 돌아온다. 종류마다 6개라 시작 지점 6곳 인원까지는 모자라기 어렵다 | 분석 |
| KI-075 | `PlayerController.ItemRelease`, `DownAction`, `Items` | **수정됨.** E로 아이템 준비를 해제해도 아이템 오브젝트가 손에 남고 대기 코루틴(`ItemActions`)도 계속 돌았다. 준비 상태를 벗어날 때(준비 해제로 Idle/Move, 준비 중 `DownAction`으로 Down) 사용 전 아이템을 `HideReadyItem`으로 숨긴다. 넉백·점프 중이라 `MoveStateCheck`가 상태를 바꾸지 못하면 준비 상태와 아이템을 그대로 둔다. 다시 준비하면 `Characater_ItemReady.Enter`가 켠다 | 분석 |
| KI-076 | `PuzzleSystem/BlockManager.cs` (`ProcessMapData`), `UISystems/GameScene/GameSceneManager.cs` (`ToggleImagesAsync`) | **수정됨.** 블록 생성이 여러 프레임에 나뉘어 끝나는데 시작 카운트는 맵 준비를 기다리지 않고 매칭 대기 10초 뒤에 시작돼, 블록이 다 생기기 전에 게임이 시작될 수 있었다. 이제 10초가 지난 뒤 이 클라이언트의 맵이 준비될 때까지(`IsMapReady`, 최대 20초 더) 기다린다. 생성이 끝난 뒤 `MapIdMessage`가 다시 오면 블록이 한 번 더 생기던 것도 무시하게 했다. 대기 중 씬을 나가면 대기를 끝낸다. 남은 것: 호스트는 자기 맵만 확인하므로 다른 클라이언트의 맵이 늦으면 그 클라이언트는 생성 중에 시작할 수 있다(확인하려면 새 메시지가 필요하다) | 재확인 |
| KI-088 | `04.Animation/Player/FIxedClips.meta`, `Fix Animate.meta`, `09.Models/Character/Player/Dog/*.meta` 등 | `FIxedClips.meta`(쓰이는 이동 클립 폴더)와 `Fix Animate.meta`에 머지 충돌 표시(`<<<<<<<< HEAD` ~ `>>>>>>>> origin/develop`)가 남아 있고, 강아지 머티리얼·텍스처 meta 여러 개와 `Eyes in_AlbedoTransparency.png.meta`에 `guid:` 줄이 두 개 있다(첫 번째가 참조되는 값). 지금은 Unity가 첫 값을 읽지만 meta를 다시 쓰거나 다른 환경에서 열 때 guid가 바뀔 위험이 있다. `.meta`는 승인 없이 고치지 않는다 | 재확인 | 미수정 |

## 4. 중복 구현

어느 쪽을 정식으로 삼을지는 팀 결정 사항이다(CLAUDE.md 4장).

| 영역 | 사용 중 | 미사용 또는 병행 |
|---|---|---|
| 사운드 | `AudioManager` | `Soundmanager`(배치되면 예외 가능), `AudioBootStrapper`, `CloneSpeaker`. `SoundPool`과 `LoginSoundSpeaker`는 동일한 코드 |
| 입력 | `ClientInputManager`(클라이언트 조작) | `Server/BackEnd/InputManager`(WASD를 `KeyMessage`로 송신)와 병행 |
| 백엔드 초기화 | `BackEndServerManager`(LoginScene) | `BackendManager`(TestServer에만 있음) |
| 메시지 체계 | `Protocol` / `DataScripts` 병행 | |
| 아이템 베이스 | `Items` | `ItemBase`(`TestItem`만 사용) |
| 해상도 | `GraphicManager` | `ResolutionManager`(LoginScene에 함께 배치, 컴포넌트는 꺼 둠) |
| 매치 요청 | `RoomUI.RequestMatch` | `MainMenuManager.RequestMatch(int)`/`RequestGroupMatch(int)`(본문 동일), `MatchingTest`(씬에 없음) |
| 사용자/맵 정보 | `UserInfo` | `MapInfo`(UserInfo를 복사해 만듦) |
| 이펙트 풀 | `EffectPool` "신규코드" 경로 | "기존코드" 경로(삭제예정 주석이 있지만 `ReturnToPool`에서 아직 사용) |

## 5. 데드 코드와 스텁

씬이나 코드에서 참조하지 않거나 본문이 비어 있다. 삭제는 승인이 필요하다.

- **빈 스텁:** `NetworkIOSystem/NetworkIOmanager`, `NetworkInputReciver`, `NetworkOutputSender`, `ClientSystem/VersionChecker`, `ClientSystem/ConfigReader`(파일을 읽지 않음), `ClientSystem/InitateLoader`(로드 코드 전부 주석), `LightSystem/Lightmanager`, `BattleSystems/MovingChecker`, `RangeChecker`, `ItemSystem/RangeBox`, `PuzzleSystem/ScreenData`, `Anim_CharacterDown`, `Character_AttackAnim`, `Character_DownAnim`, `Anim_CharacterAttack`(본문 주석)
- **씬에 없는 코드:** `MatchingTest`, `InGameUiManager`, `MatchResultUI`, `LoginSample`, `MapGameData`, `Character_GameEnd`(상태 미등록), `CombineMeshes.Combine()`(호출 주석)
- **테스트 코드:** `TypeTest`, `ScanTester`, `TestItem`, `TestUI`, `DebugMode`, `EffTest`, `Assets/efftest2.cs`(GameScene에 배치됨)
- **캐릭터 에셋(참조 없음, 2026-12-22 조사):** 프리팹 `03.Prefab/Player/puppy_V2`(머티리얼 guid 3개 유실), `NewPlayer (1)`, `Sphere`, `CatPlayer`, `Lizzard(org)`, `Lizzard.prefab` 2개(FBX guid `7268f3d541d9f8c428ed3e94985a5563` 유실), 컨트롤러 `Player Controller`, `New Animator Controller`, 클립 `04.Animation/Player/Clips/` 전체, `FIxedClips`의 약 25개, `cat_V2@*.fbx` 46개, `Shooter Pack/` 전체, 이미지 `Character Profiles/Cat·Dog·Lizzard.png`, 아이템 `Item_MinimalRazer`, `Item_WhippingMachine`, `New Prefab 11·12`. `Player Controller 1~3`은 빌드에 없는 LobbyScene에서만 쓴다
- **에셋:** `Resources/ManagerObjs/New Prefab 4~7.prefab`(스크립트 없음), `Resources/EffectPrefabs/New Prefab*.prefab`, `01.Scenes/TestScenes/New Scene.unity`, 빈 폴더 `12.JSON`
- **주석 블록:** `Server/` 아래(`WorldManager`, `Protocol`은 2026-12-23에 정리함), `BlockManager.cs:557-740`, `PlayerController`의 이전 `Move`/`ItemReady`/`ItemUse`/`GetItem`

## 6. 이름 오타 (이름을 바꾸지 않는다)

직렬화, 씬 연결, 호출자가 얽혀 있으므로 기록만 한다.
`OnRecieve`, `Initate`/`InitateLoader`, `Initalize`, `Characater_ItemReady`, `MiinimapUI`, `isPlayersConrtol`, `playerPrefeb`, `ItemOrignin`, `targat`, `charcterPosition`, `PlayTIme`, `isSeverConnect`, `AirBone`, `settngsController`, `VertiaclAngle`, `E_GamDraw`, `E_IncreseStatus`, `CharacterDameged`, `MinimalRazer`, `CharacterControllSystem`(폴더명)
