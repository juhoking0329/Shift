# Shift

Game Off 2026 팀 프로젝트. 좌우 Shift로 상자를 접고 Space를 누른 뒤 떼어 테이프를 붙이는 PC용 2D 리듬게임입니다.

## 프로젝트 열기

1. 비공개 [Shift 저장소](https://github.com/juhoking0329/Shift) 초대를 수락합니다.
2. GitHub Desktop에서 **File → Clone repository**를 선택하고 `juhoking0329/Shift`의 `main`을 받습니다.
3. Unity Hub에서 **Add → Add project from disk**를 선택하고 복제한 `Shift` 폴더를 추가합니다. 에디터는 **Unity 6.3 LTS (6000.3.22f1)** 를 사용합니다.
4. 패키지 가져오기가 끝나면 `Assets/Shift/Scenes/BoxFoldingPrototype.unity`를 엽니다. 이 씬은 빌드 씬 목록에도 등록되어 있습니다.

## 프로토타입 설정

| 위치 | 용도 |
| --- | --- |
| `Assets/Shift/Settings/FoldingControls.inputactions` | 왼쪽 Shift와 오른쪽 Shift, Space 누르기와 떼기 |
| `Assets/Shift/Settings/DefaultJudgement.asset` | Inspector에서 공통 판정 범위 조절 |
| `Assets/Shift/Scripts/JudgementSettings.cs` | 입력과 목표 박자의 시간 차이(ms)를 판정으로 변환 |

기본 채보는 1박 왼쪽 Shift, 2박 오른쪽 Shift, 3박 Space 누르기, 4박 Space 떼기 순서입니다. 판정 오프셋은 **입력 시각 − 목표 시각**이며 음수는 이른 입력을 뜻합니다.

| 오프셋 | 판정 |
| --- | --- |
| −150 ms 이상, −100 ms 미만 | 너무 빠름 |
| −100 ms 이상, −50 ms 미만 | 빠름 |
| −50 ms 이상, +50 ms 이하 | 완벽 |
| +50 ms 초과, +100 ms 이하 | 느림 |
| +100 ms 초과, +150 ms 이하 | 너무 느림 |
| ±150 ms 바깥 | 범위 밖 |

입력은 프로젝트 전체 Input Actions로 등록했습니다. 씬과 판정 설정을 기반으로 박자, 상자 이동·접기, 테이프 상태를 연결하는 것이 다음 작업입니다.

## 팀 작업

작업 브랜치를 `main`에서 만들고 변경 사항을 Pull Request로 합칩니다. 에셋을 옮길 때는 Unity의 Project 창을 사용하고 해당 `.meta`를 같이 커밋합니다. 씬과 프리팹은 변경 범위를 팀원과 맞춘 뒤 편집합니다.
