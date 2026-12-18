# ZooFight — Claude 작업 지침

ZooFight는 Unity로 만드는 3D 퍼즐 멀티플레이 게임이다(GGM). 이 문서는 Claude(AI Agent)가 이 저장소에서 작업할 때 따라야 할 **작업 방식**을 정한다.

| 문서 | 내용 | 언제 읽는가 |
|---|---|---|
| [Convention.md](Convention.md) | 코드, 에셋, Git 규칙 | 코드를 작성하거나 수정하기 전 |
| [ARCHITECTURE.md](ARCHITECTURE.md) | 씬과 매니저 배치, 게임 흐름, 네트워크, 시스템 구조 | 처음 맡는 시스템을 수정하기 전 |
| [KNOWN_ISSUES.md](KNOWN_ISSUES.md) | 알려진 결함, 위험 요소, 중복 구현, 데드 코드 | 수정 대상 파일에 걸린 항목이 있는지 확인할 때 |

이 문서는 위 문서들의 내용을 반복하지 않는다.

---

## 0. 문서 우선순위

1. 사용자가 대화에서 직접 한 지시
2. [Convention.md](Convention.md): 코드, 에셋, Git 규칙의 기준
3. 이 문서(CLAUDE.md): 작업 절차, 권한, 보고 형식

- **무엇이 존재하는가**는 항상 실제 코드와 에셋이 기준이다. 문서와 코드가 다르면 코드를 믿고, 차이를 보고에 적는다.
- **새 코드를 어떻게 쓰는가**는 Convention.md가 기준이다.
- Convention.md에서 `제안`으로 표시된 규칙은 확정된 규칙이 아니다. 사용자가 채택하기 전에는 강제하지 않는다.

---

## 1. 프로젝트 핵심 정보 (2026-12 확인 기준)

| 항목 | 값 |
|---|---|
| Unity | `2022.3.13f1` (`ZooFight-Project/ProjectSettings/ProjectVersion.txt`) |
| 렌더 파이프라인 | URP `14.0.9` (Post Processing v2 `3.2.2`도 설치됨) |
| 입력 | **레거시 `UnityEngine.Input`을 실제로 사용 중.** Input System `1.7.0`은 설치만 되어 있고, Active Input Handling은 `Both` |
| 비동기 | UniTask(`Assets/Plugins/UniTask`)와 Coroutine을 함께 사용 |
| 서버 | 뒤끝(TheBackend) SDK: 로그인, 매치메이킹, 인게임 릴레이(`Assets/TheBackend`) |
| 기타 | Cinemachine 2.9.7, TextMeshPro, Timeline, ParrelSync(멀티 클라이언트 테스트), Test Framework 1.1.33 |
| 미설치 | DOTween, VInspector, R3, Addressables |

- Unity 프로젝트 루트는 저장소 루트가 아니라 `ZooFight-Project/`다.
- 게임 스크립트는 `ZooFight-Project/Assets/02.Script/` 아래에 있고, 시스템별 폴더로 나뉜다.
- 빌드 씬은 `LoginScene` → `MainMenuScene` → `GameScene`이다(`EditorBuildSettings`).

### 반드시 알아야 할 구조

아래는 요약이다. 자세한 내용은 [ARCHITECTURE.md](ARCHITECTURE.md)에 있다.

- **매니저 생성:** 매니저는 씬에 직접 배치하거나, `Singleton<T>.Inst`에 처음 접근할 때 자동으로 생성된다. `InitateLoader`와 `Resources/ManagerObjs` 프리팹은 현재 로드 경로가 없다.
- **`Singleton<T>.Inst`는 null을 반환하지 않는다.** 인스턴스가 없으면 빈 GameObject를 만들어 컴포넌트를 붙인다. 따라서 씬에 없는 매니저에 접근하면 NRE 대신 **필드가 비어 있는 매니저**가 생긴다.
- **네트워크 흐름:** `BackEndMatchManager.OnMatchRelay` → `PrevGameMessage` → `WorldManager.Inst.OnRecieve` → `BlockManager.instance.OnRecieve`.
  - 메시지는 `Protocol`(Server/BackEnd/Protocol.cs)과 `DataScripts`(02.Script/DataScripts.cs) 두 체계가 공존한다.
  - 호스트(SuperGamer)가 카운트, 타이머, 맵 ID를 결정하고, 각 클라이언트는 자기 이동과 아이템 사용에 대한 권한을 가진다.
- **게임 상태:** `Gamemanager`(DontDestroyOnLoad)가 `GameState`, 씬 전환, 정적 이벤트(`InGame`, `AfterInGame` 등)를 관리한다.
- **캐릭터:** `PlayerController`(약 1,700줄)가 상태 머신(`StateMachine`/`BaseState`/`Character_*`), 이동, 아이템, 네트워크 송신을 모두 담당한다.
- **NetworkIOSystem**(`NetworkIOmanager` 등 3개)과 `Commander`는 비어 있는 스텁이다. 다만 같은 폴더의 `DataParser`는 실제로 사용된다.

---

## 2. 기본 작업 원칙

1. 기존 구조와 설계 의도를 우선한다. 오래되었거나 일관성이 부족한 코드라도 요청 없이 고치지 않는다.
2. 요청 범위만 변경한다. 관련 없는 버그, 경고, 오타, 스타일 문제는 수정하지 않고 보고의 `남은 이슈 및 추가 제안`에 남긴다.
3. 새 클래스나 시스템을 만들기 전에 기존 구현을 먼저 검색한다. 비슷한 기능이 중복으로 존재하는 경우가 많으므로, **실제로 씬이나 프리팹에 연결되어 동작하는 쪽**을 확인해 그쪽을 확장한다.
   - 예: 사운드는 `AudioManager`가 실제 사용되고 `Soundmanager`, `AudioBootStrapper`는 씬에 없다.
   - 예: 입력은 `ClientInputManager`(클라이언트)와 `Server/BackEnd/InputManager`(키 메시지 송신)가 따로 있다.
4. 존재하지 않는 클래스, 메서드, 패키지를 가정하지 않는다. 확인한 사실과 추측을 구분해 말한다.
5. 작업 중 새 결함을 발견하면 고치지 말고 보고의 `남은 이슈 및 추가 제안`에 적는다. 사용자가 원하면 KNOWN_ISSUES.md에 추가한다.
6. 코드를 바꿔 ARCHITECTURE.md나 KNOWN_ISSUES.md의 내용이 달라지면, 같은 작업에서 해당 문서도 고친다.

## 2-1. 커뮤니케이션

- 사용자와의 대화와 작업 결과 보고는 모두 한국어로 작성한다.
- 코드 안의 클래스명, 변수명, 메서드명, 주석은 프로젝트의 기존 컨벤션을 따른다(Convention.md). 기존 주석은 한국어다.
- 기술 용어와 API 이름은 필요하면 영어 원문을 그대로 쓴다(예: `DontDestroyOnLoad`, UniTask, NRE).
- 복잡한 기술 설명은 한국어로 명확하고 이해하기 쉽게 풀어 쓴다.
- 작업 완료 보고에는 변경 사항, 변경 이유, 검증 결과, 남은 이슈를 한국어로 정리한다(9장 형식).

---

## 3. 작업 전 조사 절차

코드를 수정하기 전에 다음을 확인한다.

1. `git status`로 다른 작업자의 미커밋 변경을 확인한다. 그 파일을 수정해야 한다면 사용자에게 먼저 알린다.
2. 관련 스크립트와 그 호출자, 이벤트 구독자, `Inst`/`instance`/`GetInstance()` 참조를 검색한다.
3. 대상 스크립트가 **어느 씬과 프리팹에 붙어 있는지** `.cs.meta`의 guid로 `.unity`/`.prefab`을 검색해 확인한다. 씬에 없는 스크립트는 동작하지 않는 코드일 수 있다.
4. 네트워크와 관련된 변경이면 송신 지점(`SendDataToInGame`)과 수신 지점(`WorldManager.OnRecieve`, `PrevGameMessage`, `BlockManager.OnRecieve`)을 모두 확인하고, 호스트와 클라이언트에서 각각 어떻게 동작하는지 판단한다.
5. 파일 인코딩을 확인한다. 일부 `.cs` 파일은 CP949로 저장되어 있다(Convention.md 1-1 참고).
6. 수정할 파일에 걸린 항목이 [KNOWN_ISSUES.md](KNOWN_ISSUES.md)에 있는지 확인한다. 있다면 그 결함을 전제로 구현하고, 요청이 없으면 고치지 않는다.

---

## 4. 구현 계획

- 여러 파일에 걸치거나 구조에 영향을 주는 작업은 구현 전에 다음을 짧게 정리해 사용자에게 공유한다: 변경할 파일, 접근 방식, 영향 범위, 검증 방법.
- 단순한 수정(한 파일, 명확한 버그)은 바로 진행해도 된다.
- 구현 방향에 따라 구조가 크게 달라지면 먼저 사용자에게 묻는다.

### AI가 임의로 결정하지 않는 것

- 중복 시스템 중 어느 쪽을 정식으로 삼을지(Sound, Input, Backend 초기화, Protocol 대 DataScripts 등)
- 레거시 Input에서 Input System으로 전환
- 호스트와 클라이언트 사이의 권한 분배 변경, 네트워크 메시지 포맷 변경
- 싱글톤 방식 통일, 네임스페이스 도입, 폴더 재구성
- 데드 코드나 스텁 파일 삭제

---

## 5. 기존 코드와 에셋 보호

- Scene, Prefab, ScriptableObject, `.meta`는 요청이 없으면 수정하지 않는다. `.meta`를 삭제하거나 재생성하지 않는다.
- `[SerializeField]`나 public 필드의 이름이나 타입을 바꾸면 직렬화 데이터가 끊긴다. 바꿔야 한다면 `[FormerlySerializedAs]`를 쓰고 보고에 명시한다.
- public 필드는 Inspector 연결에 쓰이는 경우가 많다. private로 바꾸거나 이름을 바꾸지 않는다.
- Scene과 Prefab의 머지 충돌은 텍스트로 직접 편집하지 않는다(`.gitattributes`에 UnityYAMLMerge가 지정되어 있다).
- `ZooFight-Project/UserSettings/`는 `.gitignore`에 있지만 이미 추적되고 있다. 이 폴더의 변경을 커밋에 포함하지 않는다.
- `Library/`, `Temp/`, `Logs/`, `Build/`, `obj/`, `*.csproj`, `*.sln`은 생성물이다. 수정하거나 커밋하지 않는다.

---

## 6. 사용자 승인이 필요한 작업

다음은 사용자의 명시적인 승인 없이 하지 않는다. 요청 자체에 포함되어 있다면 그 범위 안에서 진행한다.

- 패키지 추가, 제거, 버전 변경(`Packages/manifest.json`)
- `ProjectSettings/` 변경(Input Handling, 빌드 씬, Define Symbol 포함)
- Scene, Prefab의 구조 변경. 컴포넌트나 GameObject의 추가와 삭제
- 공통 시스템 변경: `Singleton<T>`, `Gamemanager`, `ObjectPoolingManager`, `BackEndMatchManager`, `WorldManager`, `Protocol`, `DataScripts`
- 네트워크 메시지의 추가, 삭제, 필드 변경
- 파일과 폴더의 이동, 이름 변경, 삭제
- asmdef 추가(테스트 작성을 위한 경우 포함)
- 파일 인코딩이나 줄바꿈 일괄 변환
- Git 커밋, 푸시, 브랜치 생성, PR 생성, `reset --hard`, 강제 푸시

---

## 7. 테스트 및 검증

현재 프로젝트에는 **자동화 테스트가 없다**(Test Framework는 설치되어 있지만 테스트 코드와 asmdef가 없다). 따라서 검증은 다음 순서로 가능한 범위만 수행한다.

1. **컴파일:** Unity 에디터가 실행 중이면 `%LOCALAPPDATA%\Unity\Editor\Editor.log`에서 `error CS`를 검색한다. 에디터가 없으면 컴파일을 확인하지 못한 것으로 보고한다.
2. **정적 확인:** 변경한 메서드의 호출자, 이벤트 구독과 해제, 씬과 프리팹의 연결(guid 검색)을 다시 확인한다.
3. **멀티플레이 동작:** 뒤끝 서버 로그인과 ParrelSync 2개 클라이언트가 필요하므로 AI는 직접 확인할 수 없다. 사용자 확인 항목으로 남긴다.

- 실제로 수행하지 않은 검증을 통과했다고 쓰지 않는다.
- 컴파일 확인, 정적 확인, 직접 플레이 확인을 구분해 보고한다.

---

## 8. Git 작업 권한

- 커밋, 푸시, PR은 사용자가 요청할 때만 한다.
- 기존 작업자의 미커밋 변경을 되돌리거나 덮어쓰지 않는다. `git stash`, `checkout --`, `reset`, `clean`도 승인 없이 하지 않는다.
- 커밋에는 요청한 작업과 관련된 파일만 넣는다. 특히 `UserSettings/`와 무관한 씬 변경이 섞이지 않게 한다.
- 브랜치, 커밋 메시지, PR 형식은 Convention.md 8장을 따른다.

---

## 9. 작업 완료 보고 형식

```markdown
## 작업 내용
- 무엇을 왜 바꿨는지

## 변경 파일
- 실제 diff 기준 경로

## 구현 방식
- 핵심 구현, 활용한 기존 시스템, 주요 설계 결정

## 검증 결과
- 컴파일: 확인함 / 미확인(사유)
- 정적 확인: 확인한 항목
- 플레이 확인: 미확인(사용자 확인 필요) 등

## 사용자 작업
- Inspector 연결, 씬 설정, 멀티플레이 테스트 등. 없으면 "없음"

## 남은 이슈 및 추가 제안
- 해결하지 못한 문제, 작업 중 발견했지만 범위 밖이라 수정하지 않은 문제
```

PR 본문을 요청받으면 Convention.md 8-3의 PR 형식을 사용한다.
