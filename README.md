# Shift

Game Off 2026 팀 프로젝트. 좌우 Shift로 상자를 접고 Space를 누른 뒤 떼어 테이프를 붙이는 PC용 2.5D 리듬게임입니다.

## 프로젝트 열기

1. 비공개 [Shift 저장소](https://github.com/juhoking0329/Shift) 초대를 수락합니다.
2. GitHub Desktop에서 **File → Clone repository**를 선택하고 `juhoking0329/Shift`의 `main`을 받습니다.
3. Unity Hub에서 **Add → Add project from disk**를 선택하고 복제한 `Shift` 폴더를 추가합니다. 에디터는 **Unity 6.3 LTS (6000.3.22f1)** 를 사용합니다.
4. 패키지 가져오기가 끝나면 `Assets/Shift/Scenes/BoxFoldingPrototype.unity`를 엽니다. 이 씬은 빌드 씬 목록에도 등록되어 있습니다.

## 상자 접기 프로토타입

1. `BoxFoldingPrototype` 씬에서 **Play**를 누릅니다.
2. **Game** 창의 첫 화면에는 닫힌 상자가 나옵니다. 상자를 클릭하거나 **Space**를 누르면 상자가 열리고 타이틀이 올라옵니다. 타이틀이 멈춘 뒤 **Space**를 다시 누르거나 타이틀을 클릭해 설정·게임 시작·종료 메뉴를 엽니다. **← / →**와 **Space / Enter**, 또는 마우스로 메뉴를 고릅니다.
3. 준비 박자 4번이 끝나면 아래 카드에 나온 키를 누릅니다. **쉬는 박**에는 기다립니다. 3박에 테이프 키를 눌러 유지하고 4박에 뗍니다.

| 상자 | 1박 | 2박 | 3박 | 4박 |
| --- | --- | --- | --- | --- |
| 양쪽 열림 | 왼쪽 Shift | 오른쪽 Shift | Space 누르기 | Space 떼기 |
| 왼쪽만 열림 | 쉬기 | 왼쪽 Shift | Space 누르기 | Space 떼기 |
| 오른쪽만 열림 | 쉬기 | 오른쪽 Shift | Space 누르기 | Space 떼기 |
| 양쪽 닫힘 | 쉬기 | 쉬기 | Space 누르기 | Space 떼기 |

입력 후 각 칸에 판정과 오프셋(ms)이 표시됩니다. 쉬는 박자는 채점에서 건너뜁니다. 채점하는 박자의 실패가 1회 이하이면 납품, 2회 이상이면 반려됩니다. 입력이 필요한 4박을 모두 완벽하게 맞추면 **모두 완벽 · 납품**이 표시됩니다.

### 스테이지와 연습

| 선택 항목 | 내용 |
| --- | --- |
| 튜토리얼 | 박자 보정, 상자 하나 접기, 90 BPM에서 상자 3개 연속 납품 |
| 1-1 첫 출근 | 100 BPM에서 양쪽이 열린 상자로 기본 패턴 연습 |
| 1-2 손에 익게 | 112 BPM에서 여러 상자 종류와 작업반장 말풍선 등장 |
| 1-3 속도를 올려! | 114에서 146 BPM까지 빨라지고 잠시 정전 발생 |
| 1-4 바쁜 작업대 | 127에서 156 BPM으로 빨라지는 혼합 상자 근무 |
| 1-5 마감 근무 | 137에서 164 BPM으로 빨라지고 정전이 발생하는 보스 근무 |

상자는 각 스테이지의 곡과 채보에 맞춰 나옵니다. 납품률 20% 미만은 C, 20% 이상은 B, 40% 이상은 B+, 60% 이상은 A, 80% 이상은 A+입니다. 80% 이상 납품하면 다음 근무가 열리고, 모든 상자를 완벽하게 포장하면 완벽 도장을 따로 기록합니다. Unity 에디터의 스테이지 선택에서는 **C**로 연습용 잠금을 풀 수 있습니다.

- 스테이지 선택에서 **T**로 튜토리얼을 다시 엽니다. 설정의 **판정 → 자동 보정**에서도 준비 박자 다음에 Space를 눌러 입력차를 측정할 수 있습니다.
- **Esc**로 일시정지합니다. **Enter** 또는 **Esc**를 누르면 3초 뒤 이어 하고, **Backspace**로 스테이지 선택에 돌아갑니다.
- 결과 화면에서 **Enter**로 재도전합니다. 클리어하면 **N**으로 다음 스테이지를 시작합니다.

### 작업 환경 설정

**설정**은 판정 탭에서 열립니다. 노트가 선에 닿을 때 **Space**를 누르면 판정과 오차가 표시됩니다. 보정값은 1 ms 또는 0.1 ms씩 바꿀 수 있습니다.

**소리**에서 음량과 음소거, **입력**에서 좌우 날개와 테이프 키를 바꿉니다. **기타**에는 언어 4종, F/J 대체 키와 번쩍임 감소가 있습니다. 첫 튜토리얼을 마치면 기타 탭에서 다시 시작할 수 있습니다. **설정 저장**을 누르면 다음 실행에도 적용됩니다.

### 아트 끼우기

`BoxFoldingPrototype` 씬의 **Rhythm Front End** 아래에서 각 화면을 선택합니다. `Background Artwork`, `Logo Artwork`, 캐릭터·로딩 상자·근무 아이콘·손 오브젝트의 **Rhythm Artwork Slot → Artwork**에 Sprite를 연결합니다. 각 슬롯은 Rect Transform으로 위치와 크기를 조절할 수 있습니다.

Play 전에 배치를 보려면 Hierarchy에서 편집할 화면을 켜고 다른 화면을 끕니다. **Opening Set**에서 오프닝 상자와 카메라를, **Title - Opening And Menu → Layout**에서 타이틀과 메뉴를 편집합니다. 탭별 설정 화면은 **Settings Screen → Settings Panel**에 있습니다.

**Rhythm Menu View → Curtain Style**에서 종이 덮개나 픽셀 암전을 고릅니다. 번쩍임 감소 설정을 켜면 픽셀 암전은 부드러운 페이드로 표시됩니다. 번역은 `Assets/Shift/Text/RhythmStrings.txt`에서 편집합니다. 실행 시 운영체제 글꼴을 사용하며, 특정 글꼴을 지정하려면 **Font Overrides**에 한국어·영어·일본어·중국어 간체 순서로 연결합니다.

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
