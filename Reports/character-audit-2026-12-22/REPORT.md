# ZooFight 캐릭터 시스템 검수 보고서 (2026-12-22)

- **대상:** 캐릭터 프리팹, Animator, 아이템(스킬), 지시자·수행자 연동, 기본 조작
- **브랜치:** `feat/commander-role`. 검수 수정 사항은 아직 커밋하지 않았다.
- **테스트 환경:** Unity 2022.3.13f1 에디터, `SingleTest` 씬(서버 없이 1인)
  - 임시 에디터 스크립트로 동작을 실행하고, 상태를 로그로 남기고, 화면을 캡처했다.
  - 스크립트는 테스트 후 삭제했다.

---

## A. 요약

| 구분 | 건수 | 내용 |
|---|---|---|
| 진행 불가(높음) 수정 | 1 | 공중에서 쓰러지면 캐릭터가 굳음, 블록 위 착지 후 점프 상태가 끝나지 않음 |
| 기능 결함 수정 | 2 | 점프 모션 미재생, 아이템 사용 중 점프로 사용 동작이 끊김 |
| 시각 결함 수정 | 3 | 승리 시 T자 자세, 손에 든 아이템 방향이 매번 다름, 손에 든 폭탄이 사라짐 |
| 보류(결정 필요) | 8 | 캐릭터 선택 매핑, 피격·기절 모션, 아이템 크기·쥐는 자세 등 (E장) |

실제로 플레이해 본 항목과 확인하지 못한 항목은 D-3에 나눠 적었다.

---

## B. 리소스 조사 (STEP 1~2)

### B-1. 캐릭터 프리팹

| 프리팹 | 쓰는 곳 | 상태 |
|---|---|---|
| `03.Prefab/Player/BasicPlayer` (고양이) | GameScene `playerPrefeb[0]` | **유일하게 완성된 캐릭터.** PlayerController, Rigidbody, Capsule(r 0.2, h 0.8), ItemPoint(오른손), 이펙트 포인트, 카메라 |
| `09.Models/.../cat/CatPlayer` | GameScene `playerPrefeb[1]` | 미완성(KI-078). Root Motion 켜짐 |
| `Lizzard(org)` | GameScene `playerPrefeb[2]`, 메뉴 2번 | PlayerController 없음 |
| `puppy_V2 (1)` (강아지) | 메뉴 1번만 | 게임용 프리팹 없음 |
| `NewPlayer (1)`, `puppy_V2`, `Sphere`, `Lizzard.prefab` ×2 | 없음 | 미사용. Lizzard는 FBX 유실 |

**주의:** 메뉴에서 강아지를 고르면 게임에서는 고양이가, 도마뱀을 고르면 BasicPlayer가 나온다(KI-082).

### B-2. 계층과 부착 지점 (BasicPlayer)

```
BasicPlayer (L3)  PlayerController · Capsule · Rigidbody
├ cat_V2  Animator(BasicMoving, Root Motion 끔) · Anim_Character
│  └ mixamorig:Hips … RightHand
│                       └ ItemPoint  (z 0.028, Y 23°)  ← 손에 드는 아이템
├ CameraPoint  CharacterCamera · CameraCollision
├ GrabPoint (0, 0.4, 0.5)   블록 잡기
└ EffectPoints / StunPoints(EF_Stun) / IncresePoints / DecresePoint
```

- PlayerController 필드 중 `SlowEffectPoint`와 `ReverseEffectPoint`가 비어 있다. 코드에서도 쓰지 않는다.

### B-3. Animator (`BasicMoving.controller`)

| 레이어 | 가중치 | 실제 사용 |
|---|---|---|
| Movement | 1 (기본 레이어) | Idle, Walking/Running 블렌드 트리, Jump, Slide/WakeUp, Stun(쓰러짐), Drink, Win/Lose |
| UpperBody (마스크) | 코드가 조절 | Drink, Throw, Cast, Smash, Pushing |
| Action | 0, 코드가 올리지 않음 | 쓰이지 않음 (Attack, Damaged, Grab, ItemPick) |
| ItemUse | 0 | 빈 상태만 있음 |

- 애니메이션 이벤트는 어느 클립에도 없다. 아이템 타이밍은 모두 코드 상수다(예: 망치 0.33초).
- 코드가 쓰는데 정의되지 않은 파라미터: `IsGameEnd`, `Recovery`, `HammerSmash`, `ItemUseCancel`, `ItemReady` (KI-083).
- 미사용 리소스 목록은 KNOWN_ISSUES 5장에 정리했다.
  - 컨트롤러 2개, `Clips/` 전체, FIxedClips 약 25개, cat_V2@ FBX 46개, Shooter Pack 등이다.
  - **삭제하지 않았다.**
- `FIxedClips.meta` 등에 머지 충돌 표시가 남아 있다(KI-088).

---

## C. 검수 결과 (STEP 3~6)

### C-1. 스킬(아이템) 흐름

| 아이템 | 준비 → 사용 → 복귀 | 결과 |
|---|---|---|
| Bomb | 던지기 → 착지 후 `ItemUseEnd` → Idle | 정상 (수정 후 손에 보임) |
| GuardDrink | 마시기 → Idle, 효과 시간 동안 손에 남음 | 정상 |
| BlockChangeScroll | 주문 → Idle | 정상 |
| CurseScroll | 주문 → Idle | 정상 |
| InkBomb | 던지기 → Idle | 정상 |
| ToyHammer | 내리찍기 → Idle | 정상 |
| BananaTrap, PowerDrink, SpiderBomb | — | 테스트 순서상 앞 아이템이 효과 중이라 **사용까지는 실행하지 못함**. 손에 드는 것까지만 확인함 |

모든 아이템이 오른손 `ItemPoint`에 붙는다. 사용한 뒤 굳는 상태는 없었다.

### C-2. 기본 조작

| 항목 | 결과 |
|---|---|
| 점프(평지) | 점프 → 착지 → Idle 복귀는 정상이었다. **모션은 재생되지 않았다** → 수정함 |
| 블록 위 착지 | **Jump 상태가 끝나지 않아 아이템 준비를 할 수 없었다** → 수정함 |
| 공중에서 쓰러짐 | **Recovery 상태에서 계속 멈춤** → 수정함 |
| 쓰러짐 → 일어남 | 2초 + 0.5초 뒤 Idle로 정상 복귀 |
| 승리 | **T자 자세** → 수정함 |

### C-3. 지시자·수행자 (기획서 대비)

| 기획(컨셉 기획서 8쪽, 대결시스템 기획서 5·6쪽) | 구현 |
|---|---|
| 팀마다 무작위로 지시자 1명을 TopView에 배치 | 일치 |
| 블록 클릭 → 방향 드래그 → 수행자에게 블록과 방향 표시 | 일치 (브래킷·화살표, 수행자는 외곽선·화살표) |
| 지시자가 이탈하면 남은 팀원에게 역할 변경 **선택권** | 없음. 재접속하면 역할이 복구된다 |
| 수행자가 모두 이탈하면 지시자에게 **선택권** | 자동으로 수행자 전환 (선택 UI 없음) |
| FSM: 피격 모션, 기절 모션 | 없음 (KI-084) |

선택권 UI와 피격·기절 모션은 기획 결정이 필요해 보류했다(E장).

---

## D. 수정 내역 (STEP 7~8)

### D-1. 사용자가 요청한 작업 (이번 세션, 커밋 완료)

| 커밋 | 내용 |
|---|---|
| `209655e4` feat | 지시자 이탈·재접속 처리, 블록 지시 표시(코너 브래킷, 수행자 아웃라인 셰이더) |
| `4634b78d` fix | 시작 직후 기절 별이 뜨고 실제 기절 때는 안 뜨던 문제 |
| `aad41d03` feat | 3인칭 카메라 벽·블록 관통 방지 (`CameraCollision`) |
| `03c0a1e8` docs | 위 세 작업의 문서 |

### D-2. 검수 중 개발자가 자율로 고친 것 (미커밋)

#### ① 공중에서 쓰러지면 캐릭터가 굳음 (진행 불가) — `PlayerController.cs`

- **원인:** 쓰러질 때 `isJump`가 남는다. 착지 처리는 Jump 상태에서만 되므로 착지 후에도 `isJump`가 풀리지 않는다.
  - 일어난 뒤 `MoveStateCheck`가 `isJump` 때문에 바로 끝나서 Recovery 상태에 계속 머문다.
  - 이 상태에서 Space를 누르면 힘 없이 Jump 상태에 들어가 땅 위에서 굳는다.
- **수정:**
  - 쓰러질 때 점프를 끝낸다.
  - 아이템 사용·쓰러짐·일어남 중에는 점프하지 않는다.
- **확인:** 공중에서 쓰러뜨린 뒤 3초 후 Idle로 복귀했다(수정 전에는 4.5초가 지나도 Recovery).

#### ② 블록 위에 착지해도 점프가 끝나지 않음 — `PlayerController.cs`

- **원인:** 착지를 ground 레이어 접촉으로만 판정했다. 블록은 레이어 8이다.
- **수정:** 접촉면이 위를 향하면(`normal.y > 0.5`) 착지로 본다. 벽과 천장 접촉은 제외한다.
- **확인:**
  - 블록 위에서 점프 → 착지 → Idle을 확인했다.
  - 이어서 아이템 준비도 가능했다(수정 전에는 Jump 상태에 머물러 준비가 막혔다).

#### ③ 점프 모션이 재생되지 않음 — `PlayerController.cs`

- **원인:** `Jump` 트리거와 `IsJump`를 켜는 코드가 없었다.
- **수정:**
  - 도약할 때 Jump 상태를 클립 0.7초 지점(웅크리기를 건너뛴 도약 지점)부터 재생한다.
  - 착지하면 Idle, Walking, Running 중 현재 이동에 맞는 상태로 0.15초에 걸쳐 돌아간다.
  - `Landing` 상태는 모션이 없어서 거치지 않는다.

| 수정 전 (공중에서도 서 있는 자세) | 수정 후 |
|---|---|
| ![](img/02_jump_before_idle_pose.png) | ![](img/03_jump_after.png) |

#### ④ 아이템 준비 중 점프 — `PlayerController.cs`

- 아이템을 준비한 상태에서 뛰면, E 키로 해제할 때와 같은 경로(`ItemReady()`)로 준비를 풀고 뛴다. 이 경로는 다른 클라이언트에도 알린다.
- 수정 전에는 준비가 풀린 줄 모르는 채로 아이템이 손에 남았다.

#### ⑤ 승리할 때 T자 자세 — `BasicMoving.controller`

- **원인:** `Win` 상태의 클립이 프로젝트에서 사라졌다(guid 유실). `Lose` 상태에도 모션이 없다.
- **수정:** 두 상태 모두 `Happy Idle`로 임시로 채웠다. **이후 사용자가 고른 클립으로 바꿨다(D-4).**
  - 쓸 수 있는 승리 클립이 없었다.
  - `Victory Idle`은 다른 리그라 뼈 높이가 맞지 않았다.
  - `Waving`은 이 리그에서 팔이 거의 움직이지 않았다.

| 수정 전 | 수정 후 |
|---|---|
| ![](img/01_win_before_tpose.png) | ![](img/04_win_after_idle.png) |

#### ⑥ 손에 든 아이템 방향이 매번 다름 — `Items.cs`

- **원인:** 풀에서 꺼낼 때 월드 회전을 identity로 둔다. 그래서 손에 대한 방향이 지급 순간 캐릭터가 보던 방향에 따라 달라졌다.
  - 같은 망치를 받았는데 국소 회전이 (339, 229, 189)일 때도 있고 (351, 322, 159)일 때도 있었다.
- **수정:** 준비할 때, 손에 붙어 있는 동안만 `ItemPoint` 기준 회전을 0으로 맞춘다.
- **확인:** 0°와 90°에서 받은 경우 모두 (0, 0, 0)이었다.
- 아이템별로 쥐는 자세를 보정하는 작업은 하지 않았다(E장).

#### ⑦ 손에 든 폭탄이 보이지 않음 — `Item_Bomb.cs`

- **원인:** Bomb만 중력 없는 일반 Rigidbody다. 캐릭터 몸에 밀려난 뒤 그 속도로 계속 흘러가서 손에서 약 5m 떨어졌다.
- **수정:** 손에 든 동안에는 Kinematic으로 두고, 던질 때(`SetParent(null)` 직후) 원래 값으로 되돌린다.
- **확인:**
  - 2초 동안 손에서 0.24m 거리를 유지했다.
  - 던지기, 착지, 복귀도 정상이었다.

| 수정 전 (손이 비어 있음) | 수정 후 |
|---|---|
| ![](img/05_bomb_before_drifted.png) | ![](img/06_bomb_after_in_hand.png) |

#### 손에 든 아이템 전체 (수정 후 방향)

- 첫 줄의 Bomb 칸은 ⑦을 고치기 전에 찍었다.
- 망치는 머리가 아래로 늘어지고, 폭탄류는 몸통만큼 크다. 둘 다 E장의 보류 항목이다.

![](img/07_items_held_a.png)
![](img/07_items_held_b.png)

### D-3. 검증 결과

| 구분 | 결과 |
|---|---|
| 컴파일 | Unity 에디터와 Roslyn 모두 오류 0 |
| 싱글 플레이 확인 (직접 실행) | ①②③④⑤⑥⑦ 수정 전 재현과 수정 후 동작. 아이템 6종의 사용→복귀 |
| 확인하지 못함 | 멀티플레이(원격 클라이언트에서 준비 해제 알림, 원격 캐릭터 표시), BananaTrap·PowerDrink·SpiderBomb 사용, 실제 키보드 입력 조작 |

- 점프 모션은 본인 화면에서만 재생된다. 다른 클라이언트는 위치만 동기화되므로 원격 캐릭터는 지금처럼 서 있는 자세로 뜬다.
- 원격 캐릭터에도 점프 모션을 보여 주려면 네트워크 메시지를 추가해야 해서 하지 않았다.

### D-4. 검수 후 사용자가 요청한 수정 (미커밋)

#### 승패 모션 — `BasicMoving.controller`, `VictoryDecision.cs`, `PlayerController.cs`

- 이긴 캐릭터는 `Waving`, 진 캐릭터는 `Running Tired`를 반복한다. FBX는 그대로 두고 `FIxedClips`에 반복 재생용 사본을 만들었다.
- `Running Tired`는 몸이 원점보다 0.54m 앞에 있어 사본에서 제자리로 옮겼다.
- 진 팀도 승리 동작을 하던 것을 팀별로 나눴다. 상대 캐릭터에도 적용된다.
- 매치에서 캐릭터의 `myTeam`이 항상 레드팀이라 블루팀은 승패 이펙트가 뒤바뀌는 상태였다. 매치 팀 정보로 판정하게 고쳤다.

왼쪽 두 장은 승리(손 흔들기, 반복 경계), 오른쪽 두 장은 패배.

![](img/08_result_win_lose_motion.png)

#### 결과 테두리 이펙트가 UI에 가림 — `VictoryDecision.cs`

- 결과가 나올 때 UI 캔버스를 이펙트와 같은 카메라로 옮겨, 이펙트가 타이머·프로필·미니맵 앞에 보인다.
- 지시자 화면은 이펙트 카메라를 쓰지 않아 바뀌지 않는다.

| 승리 | 패배 |
|---|---|
| ![](img/09_result_effect_win.png) | ![](img/10_result_effect_lose.png) |

---

## E. 보류 및 결정이 필요한 항목

| # | 항목 | 보류 이유 | KI |
|---|---|---|---|
| 1 | 메뉴 캐릭터 순서와 게임 프리팹 순서가 다름(강아지 선택 → 고양이) | 강아지 게임 프리팹이 없어 캐릭터 추가 작업이 필요 | 082 |
| 2 | ~~승리·패배 모션~~ → D-4에서 해결. 대신 매치에서 캐릭터 `myTeam`이 모두 레드팀으로 남는 문제 (블록 팀 비교에 영향 가능) | 영향 범위 확인 필요 | 090 |
| 3 | 피격 모션과 기절 모션 (기획서 FSM) | 기획 확인 필요 | 084 |
| 4 | 아이템별 쥐는 자세, 폭탄류 크기, CurseScroll 준비 중 파티클 | 아트·기획 결정 | 085 |
| 5 | Drink·Scroll이 효과 시간 동안 손에 남고 새 아이템을 받지 못함 | 의도 확인 필요 | 085 |
| 6 | 지시자·수행자 이탈 시 역할 변경 **선택권** UI | 기획의 선택 방식 결정 필요 | 080 |
| 7 | `.meta` 머지 충돌 표시, guid 중복 줄 | `.meta` 수정은 승인 필요 | 088 |
| 8 | 미사용 리소스 정리 | 삭제는 승인 필요 | 5장 |
| 9 | GameScene 시작 때마다 `AudioManager` NRE (배경음 없음) | 캐릭터 범위 밖 | 087 |
| 10 | BlockChangeScroll 이펙트 null 미확인, 바나나 이펙트 위치 | 현재는 발생하지 않음 | 086 |

바나나 미끄러짐 중 방향 조작이 되는 것은 의도된 동작이라 결함에서 뺐다.
