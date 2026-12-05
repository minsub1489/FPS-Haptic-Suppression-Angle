# FPS 다중 위협 환경에서의 거리 우선 햅틱 억제각 비교

Unity와 bHaptics TactSuit X40을 사용해, 여러 FPS 위협이 동시에 발생할 때 가까운 위협의 진동을 우선 전달하는 캡스톤 프로젝트다. 방향 인지 실험과 중앙 방어 생존전은 같은 거리 우선 억제 규칙을 사용한다.

| 모드 | 진행 | 측정 |
| --- | --- | --- |
| **실험 모드** | 중앙에 고정된 상태에서 동시 진동을 느끼고 미니맵에 인지한 위치를 표시한다. 0°, 15°, 30°, 45°, 60°, 90°를 비교한다. | 위치 응답, 방향 오차, 정밀도, 재현율, F1 |
| **게임 모드** | 중앙에서 시점을 돌려 웨이브의 적을 조준하고 공격에 대응한다. A/B 비교에서는 한 시행의 0°와 후보 각도가 같은 웨이브 배치를 공유한다. | 포착·처치·생존, 회전·포착·처치 시간, 햅틱 출력 대상 |

## 실행

1. Unity Hub에서 **Unity 6000.3.24f1**로 [GCCD_Project](GCCD_Project)를 열고 `Assets/Scenes/DistancePriorityStudy.unity`를 실행한다.
2. 착용 실험은 bHaptics Player에서 X40을 연결한 뒤 로비의 **진동 · 방향/거리 확인**으로 연결과 출력을 점검한다. 장비 없이 화면을 체험하려면 **진동 사용**을 해제한다.
3. **실험 모드**는 참가자 ID, 각도당 횟수, 진동 시간, 동시 위협 수, 실행할 각도를 설정한 뒤 **실험 시작**을 누른다. 선택한 각도는 세션마다 섞인다. 3~5초 후 동시 진동이 발생하면 미니맵에 위치를 표시하고 응답을 완료한다.
4. **게임 모드**는 **0° vs 후보 각도 · A/B 균형**을 선택하고 억제각, 짝수인 전체 시행 횟수 및 웨이브를 설정한 뒤 **게임 시작**을 누른다. 마우스로 방향을 바꾸고 좌클릭으로 사격한다. 12월 3일 v10 분석을 재현할 때는 후보 각도에 **38°**를 입력하고 [실험 설정표](docs/CAPSTONE_STUDY.md#v10-설정)를 사용한다.

## 억제각 선택

| 단계 | 확인한 결과 |
| --- | --- |
| **6개 각도 실측** | 위협 5~7개, 3명, 1,097시행을 합산했다. 측정한 여섯 조건에서 45°의 F1이 **36.52%**로 가장 높아 게임 예비실험 후보로 삼았다. |
| **45° 게임 예비실험** | 적 생성 계획을 고정하고 공격 때 다시 알리는 v9에서 2명, 4개 비교 시행의 로그를 분석했다. 누적 출력 대상은 411개에서 285개로 줄었다. |
| **연속 각도 추정** | 누적 가우시안 차이 함수로 정밀도와 재현율을 각각 적합했다. 예측 F1의 최고점은 **38.41°**였고, 45°와의 예측 차이는 **0.07%p**였다. |
| **38° 게임 검증** | v10에서 0°와 38°를 비교했다. 3명의 유효 29개 비교 시행에서 공통 위협 2,399쌍을 관찰했다. 포착률은 양쪽 **96.21%**, 누적 출력 대상은 **21.91% 감소**했다. |

21.91%는 로그에서 햅틱 전달 대상으로 선정된 위협의 누적 건수 감소율이다. 성능의 통계적 동등성과 실제 모터 진동량은 후속 검증이 필요하다. 분석 기준과 전체 결과는 [연구 설계·결과](docs/CAPSTONE_STUDY.md)에 정리했다.

## 코드와 데이터

- [각도 억제 구현](GCCD_Project/Assets/Scripts/Dts/Core/ThreatPolicy.cs), [실험 모드](GCCD_Project/Assets/Scripts/Dts/Runtime/MissionMainExperiment.cs), [게임 모드](GCCD_Project/Assets/Scripts/Dts/Runtime/MissionSurvival.cs), [게임 로그](GCCD_Project/Assets/Scripts/Dts/Runtime/SurvivalRecording.cs)
- 로비의 **CSV 저장 폴더 열기**에서 실험 기록을, **게임 CSV 폴더 열기**에서 게임 기록을 확인한다. 지표의 단위와 집계 기준은 [연구 설계·결과](docs/CAPSTONE_STUDY.md#로그와-집계)에 정리했다.
- 기존 버전의 배포 파일과 설명은 [GitHub Releases](https://github.com/minsub1489/FPS-Haptic-Suppression-Angle/releases)와 [변경 이력](STATE.md)을 참고한다.

```bash
bash scripts/run-core-tests.sh
bash scripts/run-main-settings-tests.sh
python3 -m unittest discover -s scripts/tests -p 'test_*.py'
```
