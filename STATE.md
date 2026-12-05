# GCCD 개발 인수인계

기준 시점은 2026-11-30 KST다. Unity FPS 앱 안에 **위협 방향 인지 실험**과 **좀비 생존 게임**이 있다. 실험은 억제각마다 위협의 방향과 위치를 얼마나 정확하게 표시하는지 측정한다. 게임은 억제 기능이 생존 시간, 방향 전환, 명중, 처치에 어떤 차이를 만드는지 같은 배치에서 비교한다.

이 문서를 앱의 인수인계 기준으로 사용한다. 앞으로 앱을 변경할 때마다 작업 날짜, 달라진 동작, 수정 위치, 빌드·검증 결과와 남은 확인을 이 파일에 기록한다.

## 1. 새 환경에서 시작

1. 이 문서와 같은 배포 폴더의 [GCCD-Source-Snapshot.zip](GCCD-Source-Snapshot.zip)을 풀고, 최상위 `STATE.md`를 연다. 소스 ZIP에는 `GCCD_Project/`, 테스트, 에셋과 출처 문서가 들어 있다. 기존 컴퓨터에 최신 작업 사본이 있다면 그 사본과 이 문서를 사용해도 된다.
2. Unity Hub에서 **Unity 6000.3.24f1**과 macOS·Windows Build Support를 설치한다. Hub에서 `GCCD_Project`를 열고 `Assets/Scenes/DistancePriorityStudy.unity`를 Play한다. 에셋 최초 가져오기가 끝날 때까지 기다린다. `Packages/manifest.json`과 `packages-lock.json`의 버전을 따른다.
3. 장비가 없는 환경에서는 로비에서 **진동 사용**을 끄고 실험 시작 또는 게임 시작을 누른다. 게임은 설정 후 **라운드 시작**을 한 번 더 누른다.
4. 배포는 아래 빌드 절차를 따른다. 측정 PC를 옮길 때 기존 실험·게임 결과는 각 모드의 CSV 폴더에서 별도로 복사한다.

원래 작업 사본은 ChatGPT 프로젝트의 `work/github-main-upload/`다. 브랜치는 `fix/gccd-zip-centered-experiment`, 기준 커밋은 `bf5972ea2e712d475ee8a8d3d4120da248805f2d`다. **제공한 소스 스냅샷이 최신 상태**이며 기준 커밋 이후의 로컬 수정과 미추적 파일도 포함한다. GitHub의 [GCCD 저장소](https://github.com/minsub1489/GCCD)와 이전 Releases는 과거 이력을 확인할 때 사용한다. 이번 스냅샷은 원격에 푸시하지 않았다. Git 이력 없이 현재 스냅샷에서 작업을 계속할 때는 이 디렉터리에서 새 저장소를 초기화할 수 있다.

배포 실행본은 [macOS](GCCD-macOS-HapticOnly.zip), [Windows](GCCD-Windows-HapticOnly.zip)다. 압축을 모두 풀고 `GCCD.app` 또는 `GCCD.exe`를 연다. 소스 스냅샷에는 새 빌드로 생성하는 Unity `Library/`, `Builds/`, 로그, 참가자 자료와 별도 설치 대상인 공식 SDK가 들어 있지 않다. 원래 ChatGPT 프로젝트의 `sources/`와 사용자 문서 폴더의 기존 빌드는 참조·보관용이다.

## 2. 실험 모드

- 메인에서 참가자 ID, 진행할 억제각, 각도당 반복 횟수, 동시 위협 최소·최대 수, 진동 시간, 조끼 사용, 저장 후 자동 종료를 설정한다. 배치 재현 설정에서 시드를 바꾼다. 기존 FPS 조작은 마우스 회전, 좌클릭 발사, 우클릭 조준, R 재장전, ESC 일시정지다.
- 기본 0°·15°·30°·45°·60°·90° 모두 선택, 각도당 2회, 동시 위협 2–7개, 시드 123456, 진동 1초다. 각도당 1–1000회, 진동 0.1–5초를 지원한다. 한 시행의 동시 위협 수와 한 각도에서 반복하는 시행 수는 서로 다른 값이다.
- 플레이어 위치는 중앙에 고정한다. 벽과 장애물이 없는 평면을 사용한다. 각도 사이에 배치 시드와 같은 시행 번호의 위협 배치를 공유한다. 각도 순서는 배치 시드와 독립적으로 세션마다 섞고, 실제 순서를 저장한다.
- 실험 시작 또는 이전 응답 완료 → 무작위 3–5초 → 위협 발생 및 진동 → 위치 응답을 수동 완료한다. 다음 시행은 각도 전환 안내가 표시되는 동안에도 진행된다. 표시는 비어 있어도 수동 제출 가능하며, 응답을 기다리는 중 자동 제출하지 않는다.
- 이전 실행이 꺼졌다면 저장 결과에서 완료한 각도를 먼저 확인하고 로비에서 **빠진 각도만** 체크해 새 세션을 시작한다. 선택한 각도만 다시 무작위 순서로 진행한다. 같은 배치가 필요하면 같은 시드·동시 위협 범위를 쓴다. 부분 완료한 한 각도를 선택하면 설정한 횟수대로 그 각도를 새로 시작한다. 이 로비에는 이전 세션의 부분 시행을 직접 복구하는 기능이 없다.
- 응답 지도는 화면 전체의 클릭 영역을 같은 XZ 좌표계로 변환한다. 지도 경계와 모서리까지 표시할 수 있어야 한다. Tab 지도와 ESC에서 커서·입력 잠금이 풀려야 하며, 경기로 돌아오면 다시 잠긴다.
- 결과에서 모든 위협을 같은 수준으로 취급한다. `pure-main-study-v6`에서는 가장 가까운 위협을 별도 정답으로 지정하지 않는다. 방향·위치 응답은 이벤트의 다중 표시를 사용하며 구버전과의 호환용 우선순위 열은 분석 지표에서 제외한다.

## 3. 공통 억제각과 X40

`ThreatPolicy.ApplyAngle`이 위협을 거리 오름차순으로 검사한다. 거리가 정확히 같으면 ID로 순서를 고정한다. 0°는 전부 통과한다. 각도가 0°보다 크면 이미 통과한 위협과의 **원형 방향 차 ≤ 설정각/2**인 위협의 진동을 억제한다. 통과한 위협이 다음 비교 기준이 된다. 실험 모드에서는 진동이 억제된 위협도 위치 응답의 전체 위협에 포함한다. 게임 모드에서는 모든 좀비가 등장하며 억제각 판정은 조끼 진동 대상에 적용한다. 살아남은 출력 사이에는 우선순위, 순차 재생, 우선 정답이 없다.

기본 경로는 로컬 bHaptics Player(`ws://127.0.0.1:15881/v2/feedbacks`)와 X40이다. Player에서 먼저 페어링하고, 메인 **진동 · 방향/거리 확인**에서 4방향과 거리별 세기를 검사한다. 기본 세기는 6m 100, 21m 80, 36m 60으로 보간된다. 같은 모터에 여러 위협이 걸리면 가장 큰 세기로 합성하고, 앞뒤 20채널 프레임을 한 메시지로 제출한다. 40채널 보정·부호·앞뒤 분할은 `MissionHapticEncoding`, 기본 경로는 `LocalPlayerClient`와 `BhapticsAdapter`에 있다. 기본 로컬 경로에는 API 키나 SDK2 설치가 필요 없다.

각 출력의 앞뒤 키는 새로 만든다. 정지는 그 출력 키만 끈다. 실험 모드는 2초 안에 이번 키가 Player `ActiveKeys`에 관측된 후 설정한 지속시간을 기준으로 위치 입력을 연다. 관측되지 않으면 기술 오류로 일시정지하고 진행 버튼에서 재연결을 시도한다. 실패한 시도와 사용자 응답을 같은 결과로 합치지 않는다. 게임은 장비·출력·타이밍 실패 시 해당 라운드를 오류 상태로 종료한다. `ActiveKeys` 관측은 Player 상태다. 착용자의 체감 여부는 실제 사람과 장비 점검으로 확인한다. 출력을 바꿀 때는 최소 한 위협, 다중 방향, 같은 모터 중첩, 반복 출력, 연결 끊김·재연결을 재현한다.

## 4. 게임 모드

- 메인 오른쪽 위 **게임 모드**에서 실험과 동일한 입력칸 스타일로 이름 및 설정을 입력한다. 기본 모드는 **0°와 후보 각도 비교**다. 동시 등장 단독 라운드도 실행할 수 있다. 한 마리씩 등장시키려면 웨이브당 최소·최대 좀비 수를 모두 1로 설정한다. 조끼 없이 진행할 수 있으며 이때 기록은 시연 데이터로 해석한다.
- 비교 시나리오는 **짝수 전체 시행 횟수(`comparisonCount`, 기본 2, 2~100 짝수)** 를 입력받아 `A(0°→후보 각도)`와 `B(후보 각도→0°)`를 **정확히 절반(`N/2`회)씩** 구성한 뒤 OS 암호화 난수(`RandomNumberGenerator`)로 순서를 무작위로 섞어(`SurvivalPlan.ComparisonSequence`) 한 세션에서 모든 시행(`2×N` 라운드)을 연속 진행한다. 각 시행(`pair_index`)의 두 라운드는 같은 배치 시드로 동일한 좀비 수·위치·예정 시각을 공유하며, 시행마다 배치 시드를 파생시켜 시행 간에는 새로운 배치를 사용한다. 비교 모드 후보 범위는 1–180°, 단독 모드는 0–180°다.
- 기본 후보 30°, 최대 180초, 첫 등장 3초, 웨이브 간격 7초다. 최소 12m, 최대 24m, 웨이브당 좀비 수는 기본 2~4마리이며 최소·최대를 1~12 사이로 조절할 수 있다. 웨이브별 수는 두 끝값을 포함해 무작위로 뽑는다. 최소·최대가 같으면 고정 수로 등장한다. 좀비마다 두 원 사이의 전체 면적에서 방위와 거리를 독립적으로 뽑아 같은 프레임에 생성한다. 조끼 진동은 좀비들이 투사체를 발사해 공격할 때마다 작동하며, 0°에서는 공격 중인 전체 좀비, 후보 각도에서는 억제 판정(`ThreatPolicy.ApplyAngle`)을 통과한 공격 좀비의 방향과 거리만 진동으로 전달한다.
- 플레이어는 중앙에서 방향을 돌려 제자리에 서서 투사체로 공격하는 좀비를 쏜다. 좀비는 땅 아래에서 솟아오른 뒤 생성 위치에 가만히 서서 플레이어 쪽을 바라보며 공격 유예가 지난 뒤 투사체를 발사한다. 기본 플레이어 체력 100, 투사체 속도 12m/s, 솟는 시간 0.7초, 공격 피해 20·간격 0.85초·유예 1초다. 탄창 30, 예비 탄약 무제한(`-1`), 재장전 1.7초, 발사 간격 0.13초가 기본이다. 로비에서 설정을 바꾼다. 한 라운드는 플레이어 사망 또는 제한 시간 도달로 끝나며, 새 라운드마다 체력·탄약·시선 방향·투사체를 초기화한다.
- 좀비는 머리, 몸통, 팔, 손, 다리, 발 어느 부위든 한 발이 맞으면 즉시 처치된다. 피가 실제 맞은 위치에서 잠깐 튀며, 약 0.55초 동안 뒤로 쓰러져 바닥에 남는다. 좀비 체력·몸통 피해·헤드샷 옵션이 필요했던 이전 다중 피격 규칙은 종료했다.
- 현재 씬은 폐쇄된 검문소·화물창고·쇠창살·잔해·안개를 이용한 폐허 경기장이다. 게임의 장식은 충돌 판정이 없으며 실험 평면에는 추가되지 않는다. 화면 오른쪽 아래에 탄창·예비 탄약·재장전 진행이 표시된다. 빨간 체력바가 부드럽게 줄고 연한 색 피해 표시가 약 0.27초 뒤에 따라온다.
- 게임에서 좀비가 지상에 올라온 뒤 제자리에 서서 주기적으로 으르렁거리며(이동하지 않으므로 발소리는 재생하지 않는다), 투사체로 공격할 때마다 그 좀비의 위치와 방향에서 모노 3D 공간 공격음(`projectile-attack`)을 재생한다. 맞으면 명중음을 내고 짧은 사망음이 이어지며 시체가 바닥에 닿는 프레임에 충돌음을 낸다. 좀비마다 좌우 방향과 거리에 따라 들리는 3D 소리이며, 게임을 멈추면 함께 정지한다. 발성은 artisticdude의 CC0 음원을 사용했다. [Zombies Sound Pack](https://opengameart.org/content/zombies-sound-pack)
- 게임 발사음은 Franki-01234의 실제 AKM 공포탄 녹음에서 첫 발과 잔향을 편집한 약 0.57초 WAV다. Unity 리소스 `Defense/Audio/AKM/akm-fire`를 게임 모드에서 읽는다. 실험은 원래 `Realism/Audio/rifle-shot`을 읽는다. [AKM 음원 원본 및 CC0](https://freesound.org/people/Franki-01234/sounds/201670/)
- 좀비 모델과 애니메이션은 Pixelhouse의 CC BY 3.0 에셋이다. 배포에는 `ZOMBIE_ATTRIBUTION.txt`와 `AKM_ATTRIBUTION.txt`를 포함한다. [좀비 원본](https://opengameart.org/content/zombie)

## 5. 결과 데이터

실제 위치는 모드 로비의 CSV 폴더 버튼으로 확인한다. 루트는 Unity의 `Application.persistentDataPath`다. 회사명은 `GCCD`, 앱 이름은 `Distance Priority Haptic Study`다. 숨김 폴더를 포함할 수 있어 직접 경로를 복사하기보다 앱 버튼을 쓰는 편이 안전하다.

| 구분 | 폴더와 구조 | 용도 |
|---|---|---|
| 실험 | `ExperimentData/MAIN_EXPERIMENT/<세션>/study/` | `session.json`에 설정·실제 각도 순서·시드·버전. `journal/*.started.json`과 `*.committed.json`은 체크섬을 포함한 시도 원본. `trials.csv`는 시행, `threats.csv`는 위협, `angle_summary.csv`는 각도별 집계 |
| 실험 위치 응답 | 같은 세션의 `csv/` | `events.csv`는 이벤트별 precision·recall·F1 및 방향·거리·위치 오차, `positions.csv`는 개별 위협과 표시의 대응, `summary.csv`는 출력 그룹별 합계. 전체 정답 위치 평가에 사용 |
| 게임 공통 | `ExperimentData/GAME_MODE/<세션>_<참가자>/` | `session.json`에 설정·배치 시드·순서 번호·실제 각도 순서(`angle_order_deg`). `settings.minZombieCount`와 `settings.maxZombieCount`에 개수 범위를 저장한다. `planned_waves.csv`에 전체 좀비의 위치·예정 시각과 `threat_id`, `spawn_selected`, `haptic_suppressed`가 있으며, `slot`은 `annulus`로 기록한다. |
| 게임 라운드 | 같은 게임 세션 | `rounds.csv`에 실제 생존 시간(초), 종료 이유, 유효 값, 체력·발사·명중·처치. `comparison.csv`에 두 라운드의 후보−0° 생존 시간 차이 |
| 게임 위협·입력 | 같은 게임 세션 | `threats.csv`에 위협별 실제 발생, 시선 전환·조준·첫 명중·처치 지연(초), 실제 생성 좌표, 진동 억제 여부. `camera.csv`에 약 20Hz 시선 기록. `haptics.csv`에 전체 좀비 수(`candidate_count`), 진동 대상 수(`threat_count`), 진동 요청과 Player 관측 상태 |

실험의 단일 위협 우선순위·정오 열은 구버전 호환용이다. 위치 응답은 전체 위협을 분모로 하는 이벤트 지표를 읽는다. 거리 우선 정렬은 억제 알고리즘에만 사용한다. 기술 오류·미완료를 정상 무응답과 구별하고, 화면 체험 그룹과 착용 요청 그룹을 합치지 않는다.

게임 메타데이터의 `algorithm`은 `center-survival-v10`이다. 적이 생성 위치에 가만히 서서 투사체로 원거리 공격을 수행하고, 공격할 때마다 억제각을 적용해 진동하며 공격 방향에서 3D 소리를 낸다. 비교 모드에서는 전체 시행 횟수(짝수 `N`)를 입력받아 `A(0°→억제각)`와 `B(억제각→0°)`를 각각 `N/2`회씩 무작위 순서로 연속 진행한다. `v9`는 제자리 투사체·공격 시 진동/오디오, `v8`은 접근 근접 공격 + 진동만 억제(배치 공유), `v6`과 `v7`에서는 억제각에 따라 실제 생성 수가 달라졌으므로 해당 기록은 다른 조건으로 해석한다. `v5`는 좀비 3D 효과음, `v4`는 한 발 처치, `v3`은 구역 내부 무작위 배치, `v2`는 고정 반경 방식이다.

게임의 `comparison.csv`에서 **eligible**은 조끼 사용, 두 라운드 유효 종료, 해당 라운드에서 요청한 신호의 Player 관측을 요구한다. 후보−0°의 양수는 후보 조건에서 더 길게 생존했다는 뜻이다. `time_limit`은 제한 시간까지 생존한 사례이며 실제 사망 시각이 아니다. 생존 분석에서 우측 검열로 취급한다. 조준은 목표 방위 ±10° 안에 0.1초 이상 머문 동작으로 측정한다. 시선 전환·조준 시간은 입력 기반 측정치이므로 실제 인지 시각과 구별한다. 완료 전 강제 종료된 게임 세션은 현재 라운드의 메모리 기록이 저장되지 않을 수 있다.

피드백의 30° F1 46.91%는 과거 측정값이다. 새 실험의 결과를 주기 전에는 후보 각도의 근거 자료로만 사용한다. 같은 조건에 같은 배치를 적용하고, 장비 오류를 분리한 후 각도별 F1·효과 크기·불확실성을 비교한다. 다음 실측에서 기대하는 최소 차이와 제외 기준을 먼저 정한다.

## 6. 코드 위치

아래 C# 경로는 `GCCD_Project/Assets/Scripts/Dts/` 기준이다.

| 작업 | 시작 파일 |
|---|---|
| 메인 로비, 각도 선택과 빠진 각도 재실행 | `Runtime/ModernInterfaceCenteredLobby.cs` |
| 본 실험 일정, 연결 확인, 각도 전환·일시정지 | `Runtime/MissionMainExperiment.cs`, `Core/Recognition/StudySession.cs`, `Core/Recognition/StudyPlanner.cs` |
| 위협·미니맵·좌표 응답·점수 | `Runtime/MissionThreatResponse.cs`, `Runtime/ModernInterfacePresentation.cs`, `Core/MissionSpawnPlanner.cs`, `Core/MissionLocationResponse.cs`, `Core/MissionLocationScorer.cs` |
| X40·억제각·동시 진동 | `Haptics/LocalPlayerClient.cs`, `Haptics/BhapticsAdapter.cs`, `Core/MissionHapticEncoding.cs`, `Core/ThreatPolicy.cs` |
| FPS 발사·재장전·조준, 모드에 따른 오디오 | `Runtime/MissionDemo.cs`, `Runtime/ZombieAudio.cs` |
| 게임 설정·순서·난이도·좀비 전투 | `Core/SurvivalSettings.cs`, `Core/SurvivalPlan.cs`, `Runtime/MissionSurvival.cs`, `Runtime/ZombieVisual.cs` |
| 게임 로비·체력바·탄약 HUD·피격 연출·경기장 | `Runtime/ModernInterfaceSurvival.cs`, `Runtime/SurvivalArenaPresentation.cs`, `Runtime/MissionPresentation.cs`, `Assets/Resources/Realism/UI/Operator.uss` |
| 기록과 결과 | `Core/Recognition/StudyFileLog.cs`, `Runtime/MissionResults.cs`, `Runtime/SurvivalRecording.cs` |
| 자동 검증 | `Runtime/CenteredBaselineProbe.cs`, `Runtime/MainStudyPlayerSmoke.cs`, `Runtime/SurvivalPlayerSmoke.cs`, `scripts/tests/` |

기존 `README.md`와 `docs/`에는 별도 실험 A, 실내 작전, 이전 채점과 진동 버전의 설명도 남아 있다. 최신 실행 흐름과 분석 기준은 이 문서, 실제 진입점 및 최신 CSV 스키마를 우선한다. `docs/FREE_ASSETS.md`, 에셋별 LICENSE·ATTRIBUTION, `docs/WEARABLE_OUTPUT_REPAIR.md`, `docs/MINIMAP_BOUNDARY_FIX.md`는 세부 이력 확인에 사용한다.

## 7. 빌드와 검증

저장소 루트에서 실행한다. macOS의 기본 Unity Hub 설치를 예시로 들었으며, 다른 운영체제에서는 같은 버전의 Unity 실행 경로를 지정한다. 코어 스크립트는 시스템 Mono가 있으면 이를 사용하고, 기본 macOS 설치에서는 Unity 내장 Mono를 사용한다.

```sh
sh scripts/run-core-tests.sh
sh scripts/run-main-settings-tests.sh
python3 -m unittest discover -s scripts/tests -p 'test_*.py'

UNITY="/Applications/Unity/Hub/Editor/6000.3.24f1/Unity.app/Contents/MacOS/Unity"
mkdir -p .test-build
"$UNITY" -batchmode -nographics -quit -projectPath "$PWD/GCCD_Project" \
  -executeMethod GCCD.Editor.CenteredBaselineValidation.BuildBoth \
  -logFile "$PWD/.test-build/build.log"

"$UNITY" -batchmode -nographics -projectPath "$PWD/GCCD_Project" \
  -executeMethod GCCD.Editor.CenteredBaselineValidation.Run \
  -logFile "$PWD/.test-build/experiment.log"

"$PWD/GCCD_Project/Builds/GCCD-Centered/macOS/GCCD.app/Contents/MacOS/Distance Priority Haptic Study" \
  --survival-smoke-test --survival-smoke-output "$PWD/.test-build/game-smoke" \
  -screen-width 1600 -screen-height 900 -logFile "$PWD/.test-build/game.log"
```

빌드 출력은 `GCCD_Project/Builds/GCCD-Centered/{macOS,Windows}/`다. Windows는 `GCCD.exe`와 같은 폴더의 Unity 데이터 파일 전부가 필요하다. macOS는 `GCCD.app` 하나를 실행 권한을 보존하는 방식으로 압축한다. 에셋 출처와 사용 안내를 함께 넣고, ZIP 전체를 검사한다. 검증과 배포는 같은 Unity 소스로 실행한다. 배포 ZIP과 소스 ZIP에는 실제 참가자 CSV가 필요 없다.

| 2026-11-24 검증 | 결과 |
|---|---|
| 코어 검사 | 116 통과 |
| 메인 설정 검사 | 9 통과 |
| 분석 스크립트 검사 | 7 통과 |
| Unity 실험 검증 | `CENTERED_BASELINE_PASS`. 로컬 모의 Player와 실제 WebSocket 경로, 위치 표시, 중앙 고정, 수동 응답 |
| 실제 macOS 게임 실행 | `SURVIVAL_PLAYER_PASS`. 조끼 사용·미사용 설정에서 무작위 각도 순서 및 실제 순서 저장, 좀비 수 범위 입력, 두 각도에서 개수·위치·예정 시각 일치, 진동 대상만 억제, 좀비·헤드샷, 사망·시간 제한, 게임 CSV, 빨간 피해 지연 체력바, 오른쪽 탄약 및 재장전, AKM 클립 로드, 몸통·머리 한 발 처치, 피격점의 피 효과, 뒤로 넘어짐과 바닥 접촉, 쓰러진 자세 유지, 구역 내부 실제 등장과 계획 CSV 일치, 좀비 접근·명중·사망·충돌음, 일시정지 연동 |
| Unity 빌드 | Windows64와 macOS 모두 `CENTERED_BUILD_PASS` |

남은 현장 확인은 Windows PC에서 직접 실행, 이번 빌드의 실제 X40 착용 검증(동시·순차·여러 진동 길이), 사용자 장비에서 AKM과 좀비 효과음의 음량 균형을 듣는 일이다. 자동 검사의 CSV는 테스트 자료다. 이전 키 분리 버전의 실제 착용 검사에서는 사용자가 두 번 모두 느꼈다고 확인했으며, 이번 빌드에서 새 착용 검사는 수행하지 않았다.


## 8. 변경 이력

### 2026-12-02 · A/B 균형 무작위 다회 시행 비교 (`center-survival-v10`)

- 비교 모드 로비에 **전체 시행 횟수**(`comparisonCount`, 기본 `2`, `2~100` 짝수)를 추가해, `A(0°→억제각)`와 `B(억제각→0°)`가 각각 `N/2`회씩 정확히 같은 횟수로 포함되도록 한 뒤 OS 암호화 난수(`RandomNumberGenerator`)로 전체 시행 순서를 무작위 셔플해 한 번에 연속 진행하도록 구현했다(예: `10` 입력 시 `A` 5회 + `B` 5회 = 총 10회·20라운드).
- 시행마다 파생 시드로 새 웨이브 배치를 생성하되 같은 시행의 두 라운드는 동일한 배치를 공유하고, `session.json`(`comparison_count`, `pair_order`), `rounds.csv`(`pair_index`, `pair_order`, `pair_round`), `comparison.csv`(`pair_index`, `pair_order`)에 각 시행의 순서와 결과를 기록한다. HUD에는 `시행 k / N · 라운드 r / 2N`만 표시해 진행 중 `A`/`B` 및 각도를 노출하지 않는다.

### 2026-11-30 · 제자리 정지 및 투사체 공격 모드 (`center-survival-v9`)

- 게임 모드 적이 땅에서 솟아오른 뒤 플레이어에게 다가가지 않고 생성 위치에 가만히 서서(`fury` 애니메이션) 중앙의 플레이어를 향해 투사체를 발사하도록 변경했다.
- 조끼 진동은 웨이브 생성 시점이 아니라 **적이 공격(투사체 발사)할 때마다** 발생하며, 현재 살아 있는 공격자 집합에 억제각(`ThreatPolicy.ApplyAngle`)을 적용해 통과한 방향·거리만 진동한다.
- 공격 시 좀비 위치에 전용 모노 3D 공간 음원(`Zombie attack audio`, `projectile-attack`)을 재생해 공격 방향과 거리가 오디오로도 구분되도록 했다.
- 투사체는 발사 직후부터 공격 간격(`attackInterval`)마다 발사되며, 설정 가능한 투사체 속도(`projectileSpeed`, 기본 `12 m/s`, `2~60 m/s`)로 날아와 플레이어에게 명중하면 `attackDamage`만큼 체력을 감소시킨다. 투사체는 충돌체(Collider)가 없어 플레이어의 사격 레이캐스트를 가리지 않는다.
- 기존 프로젝트(`gccd_haptic_only_2026-11-30`)는 유지하고 실험 모드, 웨이브/시드/억제각 판정, X40 진동, 경기장, 총기, HUD, CSV 스키마 등 나머지 동작은 그대로 보존했다.
- 비교 게임의 각도 순서는 `RandomNumberGenerator` 기반의 무작위 블록 크기(4 또는 6) 치환(`SurvivalPlan.NextComparisonSlot`)을 사용해 예측 불가능성과 0°/억제각 균형을 동시에 보장한다.
- 관련 코드 `SurvivalSettings.cs`, `SurvivalPlan.cs`, `ModernInterfaceSurvival.cs`, `ZombieVisual.cs`, `ZombieAudio.cs`, `MissionSurvival.cs`, `MissionDemo.cs`, `SurvivalRecording.cs`, `SurvivalPlayerSmoke.cs`, `CoreTests.cs`.

### 2026-11-30 · 진동만 억제하고 좀비 배치 공유

- 최소·최대 좀비 수에서 웨이브마다 개수를 뽑는다. 개수와 위치는 배치 시드로 재현하고, 비교 세션의 0°·후보 각도 라운드가 같은 계획을 사용한다. 두 각도의 진행 순서는 매 세션 추첨한다.
- 웨이브의 모든 좀비가 동시에 생성된다. 조끼 진동 대상은 같은 웨이브의 좀비 중에서 억제 규칙에 따라 결정된다.
- 게임 기록 버전은 `center-survival-v8`이며, 계획과 실제 위협 CSV에 진동만 억제된 좀비를 표시한다. 관련 코드 `SurvivalPlan.cs`, `SurvivalSettings.cs`, `MissionSurvival.cs`, `ModernInterfaceSurvival.cs`, `SurvivalRecording.cs`.

### 2026-11-30 · 게임 모드 각도 순서 무작위화

- 비교 게임의 0°와 후보 각도 순서를 조끼 사용 여부에 관계없이 세션마다 독립적으로 무작위 결정한다. 배치 시드는 기존과 같아 두 조건이 같은 후보 배치를 공유한다.
- 세션 파일에 `angle_order_deg`를 추가하고 기존 `ordering_slot`과 라운드 CSV도 실제 순서에 맞춘다. 기존 데이터와 CSV 열은 유지한다.
- `SurvivalRecording.cs`와 `SurvivalPlayerSmoke.cs`를 수정했다. 조끼 사용·미사용 설정 각 32개 세션에서 양쪽 순서 출현과 기록 일치, 실행본의 두 라운드를 확인했다. Windows는 빌드 확인만 수행했다.

### 2026-11-24 · 이전 실행본 정리

- 사용자의 용량 정리 요청에 따라 이전 게임 배포 폴더와 프로젝트 내부의 이전 MainExperiment·RecognitionA 빌드를 삭제했다.
- 최신 WaveCount 배포물, 현재 소스, 현재 GCCD-Centered 빌드와 사용자 자료를 보존했다.

### 2026-11-24 · 웨이브당 좀비 수 하나로 설정

- 가까운·먼 그룹의 인원 및 기준 방향 간격을 제거했다. 게임 메인에서 **웨이브당 좀비 수**를 1~12로 정한다. 기본은 2다. 내부 실습 버튼은 정면 한 마리 연습을 계속 연다.
- 후보마다 360° 방위와 최소·최대 거리 사이의 면적 기준 위치를 독립 추첨한다. 0°는 설정한 수대로 동시 등장한다. 억제각이 있으면 실제 생성 수는 설정한 수보다 적을 수 있다. 후보 배치 시드는 비교 라운드가 공유한다.
- 관련 코드 `SurvivalSettings.cs`, `SurvivalPlan.cs`, `ModernInterfaceSurvival.cs`, `MissionSurvival.cs`, `SurvivalRecording.cs`. 게임 기록 버전은 `center-survival-v7`이고, CSV의 기존 열을 유지한다.

### 2026-11-24 · 웨이브 동시 생성

- 웨이브의 후보 전체를 한 번에 판정하고 거리 기준 억제에서 남은 개체만 그 프레임에 생성한다. 같은 웨이브의 억제 대상은 이후에 추가 생성되지 않는다. 생성 목록과 조끼에 요청하는 목록을 일치시켰다.
- 순차 등장 설정을 제거했다. 비교는 같은 후보 배치를 사용한 0° 한 라운드와 후보 각도 한 라운드다. 실험 모드의 억제 방식은 기존과 같다.
- 변경 위치는 `SurvivalPlan.cs`, `SurvivalSettings.cs`, `MissionSurvival.cs`, `ModernInterfaceSurvival.cs`, `SurvivalRecording.cs`다. `planned_waves.csv`에 후보와 선택 여부, `haptics.csv`에 `candidate_count`를 추가했다. 실제 생성된 위협만 `threats.csv`에 남긴다.
- 실행본에서 0° 전원 동시 등장, 억제 대상 미생성, 여러 개체가 남는 웨이브의 동일 등장 시각, 계획과 실제 기록 일치를 확인한다.

### 2026-11-24 · 좀비 접근·명중·사망 효과음

- 좀비마다 목소리와 지면 소리를 내는 두 공간 음원을 둔다. 지상에서 이동할 때 발소리, 접근 중 반복 으르렁거림, 피격 즉시 명중음, 약 0.28초 뒤 사망음, 바닥 접촉 프레임에 충돌음을 재생한다. 재생 간격과 음높이는 같은 웨이브에서 각도 조건 간 동일하다.
- 기존 디펜스 브랜치에 들어 있던 artisticdude의 CC0 목소리를 모노로 편집했다. 발소리와 바닥·명중 충격은 해당 브랜치에서 합성한 소리를 편집해 사용한다. 소스의 `Assets/Resources/Defense/Audio/Zombie/ATTRIBUTION.txt`와 배포의 `ZOMBIE_AUDIO_ATTRIBUTION.txt`에 출처를 기록했다.
- 관련 코드 `ZombieAudio.cs`, `MissionSurvival.cs`, `MissionMovement.cs`, `ZombieVisual.cs`. 실험 모드에는 좀비 음원을 만들지 않는다. 게임의 분석 버전은 `center-survival-v5`이며 저장 열과 폴더는 유지된다.

### 2026-11-24 · 한 발 처치, 피격 효과와 시체의 지면 접촉

- 머리와 몸통 외에 팔다리·손·발도 움직임을 따라 피격 판정을 갖게 했다. 유효한 한 발이 맞으면 모든 피격 판정을 끄고 공격을 멈춘다. 최초 명중과 처치 시각이 같다. 게임 설정에서 좀비 체력, 몸통 피해, 헤드샷 한 발 처치 선택을 제거했다.
- 게임의 조준점 처치 ×를 맞은 지점에서 튀는 짧은 피 효과로 교체했다. 지면이나 구조물의 발사 효과는 기존대로 표시된다.
- 기존 코드는 사망 메시의 바닥 높이에 모델 크기를 두 번 적용하고 있었다. 사망 애니메이션의 최종 자세에서 스케일 보정된 메시를 얻어 월드 크기를 한 번만 적용한다. 모델이 바닥에 밀착하도록 높이를 계산하고 쓰러진 자세를 고정한다. [Unity BakeMesh API](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/skinnedmeshrenderer/bakemesh)
- 관련 코드 `ZombieVisual.cs`, `MissionDemo.cs`, `MissionSurvival.cs`, `MissionPresentation.cs`, `ModernInterfaceSurvival.cs`, `SurvivalSettings.cs`, `SurvivalRecording.cs`. 게임 기록의 열과 폴더를 유지하고 게임 알고리즘 버전을 `center-survival-v4`로 변경했다.

### 2026-11-24 · 원형 구역 전체에 좀비 배치

- 게임의 최소·최대 등장 거리 사이에서 각 좀비의 방위와 거리를 시드로 정한다. 거리 제곱을 균등 추첨해 같은 면적이 같은 확률을 갖도록 했다. 한 마리 모드도 구역 내부에서 등장하며, 조작 연습은 정면에서 거리만 추첨한다.
- 각 웨이브의 위치를 거리순으로 나눠 근거리 먼저 모드에 적용한다. 같은 비교 세션 안에서 0°·후보 각도는 추첨 위치와 등장 일정을 공유한다.
- `SurvivalPlan.cs`에서 위치를 한 번 정하고 `MissionSurvival.cs`와 `SurvivalRecording.cs`가 함께 읽는다. CSV 열 구조를 유지하고 게임 메타데이터에 새 알고리즘 버전을 쓴다.
- 검증 항목에 거리 범위와 면적 분포, 360° 회전, 가까운 그룹 순서, 시드 재현, 실제 등장 좌표와 계획 CSV의 일치를 추가했다.

### 2026-11-24 · 좀비 처치 표시

- 게임에서 좀비의 마지막 자세에 뒤로 넘어지는 동작을 적용했다. 바닥 높이는 처치 시점의 메시로 계산한다. 사망 즉시 두 피격 판정을 끄고, 시체는 정해진 시간 뒤 정리한다.
- 처치 시 조준점에만 잠깐 붉은 ×를 표시한다. 기존 일반 피격 반응, 몸통 피해, 헤드샷 설정, 억제각, 진동, CSV 기록 규칙을 유지했다.
- 수정 위치는 `Runtime/ZombieVisual.cs`, `Runtime/MissionSurvival.cs`, `Runtime/ModernInterfaceSurvival.cs`, `Assets/Resources/Realism/UI/Operator.uss`다. `SurvivalPlayerSmoke`에 비치명타, 헤드샷, 처치 표시, 바닥 접촉 검사를 추가했다.
- 실험 자동 검사에서 앱의 응답 화면이 열린 뒤 모의 Player의 전송 작업도 완료될 때까지 기다리도록 검사만 수정했다. `CenteredBaselineProbe.cs`에서 변경했다. 실험 앱의 로직 변경은 없다.
- macOS 게임 실행과 실험 모의 장비 검사, Windows·macOS 빌드를 확인했다. Windows 실제 실행과 X40 착용 확인은 남아 있다.

### 2026-11-24 · 검문소 경기장과 인수인계 문서

- 게임 경기장을 폐허가 된 검문소로 교체하고 오른쪽 탄약·재장전 UI와 빨간 피해 지연 체력바를 추가했다. CC0 AKM 공포탄 녹음에서 첫 발과 잔향을 편집해 게임 발사음으로 적용했다.
- 두 모드의 사용·설정, 진동 구성, CSV, 코드 경로, 빌드와 검증을 이 문서에 모았다. 동일 소스를 포함하는 이동용 ZIP을 만들었다.
