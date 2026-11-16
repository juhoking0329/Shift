# Shift

Game Off 2026 팀 프로젝트. 좌우 Shift로 상자를 접고 Space를 누른 뒤 떼어 테이프를 붙이는 PC용 2D 리듬게임입니다.

## 프로젝트 열기

1. 비공개 [Shift 저장소](https://github.com/juhoking0329/Shift) 초대를 수락합니다.
2. GitHub Desktop에서 **File → Clone repository**를 선택하고 `juhoking0329/Shift`의 `main`을 받습니다.
3. Unity Hub에서 **Add → Add project from disk**를 선택하고 복제한 `Shift` 폴더를 추가합니다. 에디터는 **Unity 6.3 LTS (6000.3.22f1)** 를 사용합니다.
4. 패키지 가져오기가 끝나면 `Assets/Shift/Scenes/BoxFoldingPrototype.unity`를 엽니다. 이 씬은 빌드 씬 목록에도 등록되어 있습니다.

## 상자 접기 프로토타입

1. `BoxFoldingPrototype` 씬에서 **Play**를 누릅니다.
2. **Game** 창을 클릭하고 **← / →**로 튜토리얼이나 스테이지를 고른 뒤 **Enter**를 누릅니다.
3. 준비 박자 4번 다음 클릭부터 아래 카드에 나오는 키를 누릅니다. **REST**는 쉬는 박자입니다. **SPACE DOWN**에서 누른 Space는 **SPACE UP**에서 뗍니다.

| 상자 | 1박 | 2박 | 3박 | 4박 |
| --- | --- | --- | --- | --- |
| 양쪽 열림 | 왼쪽 Shift | 오른쪽 Shift | Space 누르기 | Space 떼기 |
| 왼쪽만 열림 | 쉬기 | 왼쪽 Shift | Space 누르기 | Space 떼기 |
| 오른쪽만 열림 | 쉬기 | 오른쪽 Shift | Space 누르기 | Space 떼기 |
| 양쪽 닫힘 | 쉬기 | 쉬기 | Space 누르기 | Space 떼기 |

입력 후 각 칸에 판정과 오프셋(ms)이 표시됩니다. 쉬는 박자는 채점에서 건너뜁니다. 채점하는 박자의 실패가 1회 이하이면 납품, 2회 이상이면 반려됩니다. 입력이 필요한 4박을 모두 완벽하게 맞추면 `ALL PERFECT`가 표시됩니다.

### 스테이지와 연습

| 선택 항목 | 내용 |
| --- | --- |
| Tutorial | 90 BPM에서 상자 3개를 연속으로 납품하면 완료 |
| First Shift | 100 BPM에서 양쪽이 열린 상자로 기본 패턴 연습 |
| Line Change | 112 BPM에서 여러 상자 종류를 섞고 작업반장 말풍선 등장 |
| Overtime | 114에서 146 BPM까지 상자마다 빨라지고 잠시 정전 발생 |

스테이지는 상자 10개로 구성한 테스트 채보입니다. 80% 이상 납품하면 클리어하며 90%, 100%에서 반응이 달라집니다. 채점하는 모든 박자를 완벽하게 맞추면 다음에 스테이지를 고를 때 퍼펙트 도장이 표시됩니다. 각 스테이지는 선택 화면에서 바로 테스트할 수 있습니다.

- **C**는 선택 화면에서 타이밍 보정을 시작합니다. 준비 박자 다음부터 클릭에 맞춰 Space를 누르면 입력 차이를 계산해 저장합니다. **Delete**로 보정값을 초기화할 수 있습니다.
- **Esc**로 일시정지합니다. **Enter** 또는 **Esc**를 누르면 3초 뒤 이어 하고, **Backspace**로 스테이지 선택에 돌아갑니다.
- 결과 화면에서 **Enter**로 재도전합니다. 클리어하면 **N**으로 다음 스테이지를 시작합니다.

### 에디터에서 화면 배치

Play를 누르기 전에도 Scene 창에서 입체 작업장을 배치할 수 있습니다. Inspector에서 **Main Camera**의 위치와 각도, **Factory Set**의 메시와 머티리얼, **Box Folding UI → Layout**의 글꼴과 배치를 조절합니다.

| 오브젝트 | 수정할 내용 |
| --- | --- |
| `Factory Set/Conveyor` | 입체 벨트, 상자, 날개와 테이프 |
| `Factory Set/Conveyor/Box Entry`와 `Box Exit` | 상자가 들어오고 나가는 지점 |
| `Scoreboard` | 제목, BPM, 납품과 반려 수 표시 위치 |
| `Beat Cards` | 네 박자의 입력 안내와 판정 표시 위치 |
| `Mode Panel`, `Foreman Bubble`, `Blackout` | 메뉴와 방해 연출의 배치 및 색 |

날개는 `Left Hinge`, `Right Hinge`의 로컬 Z축을 기준으로 접힙니다. 메뉴 패널, 말풍선과 정전 레이어를 편집 중에 미리 볼 때는 해당 오브젝트를 켜고, 확인 후 다시 끕니다.

### 판정과 박자 조절

| 위치 | 용도 |
| --- | --- |
| Project 창의 `Assets/Shift/Settings/DefaultJudgement.asset` | Inspector에서 `Perfect Window Ms`, `Success Window Ms`, `Recognition Window Ms` 조절 |
| Hierarchy의 `Box Folding Prototype` | Inspector의 `Stages`에서 시작·마지막 BPM, 상자 순서, 방해 연출 종류·발생 위치 조절 |

설정 이름에 마우스를 올리면 한국어 설명을 볼 수 있습니다.

설정을 조절한 뒤 같은 스테이지를 시작하면 채보를 비교할 수 있습니다. 화면의 판정 오프셋은 **보정한 입력 시각 − 목표 시각**이며 음수는 이른 입력을 뜻합니다.

| 오프셋 | 판정 |
| --- | --- |
| −150 ms 이상, −100 ms 미만 | 너무 빠름 |
| −100 ms 이상, −50 ms 미만 | 빠름 |
| −50 ms 이상, +50 ms 이하 | 완벽 |
| +50 ms 초과, +100 ms 이하 | 느림 |
| +100 ms 초과, +150 ms 이하 | 너무 느림 |
| ±150 ms 바깥 | 범위 밖 |

## 팀 작업

작업 브랜치를 `main`에서 만들고 변경 사항을 Pull Request로 합칩니다. 에셋을 옮길 때는 Unity의 Project 창을 사용하고 해당 `.meta`를 같이 커밋합니다. 씬과 프리팹은 변경 범위를 팀원과 맞춘 뒤 편집합니다.
