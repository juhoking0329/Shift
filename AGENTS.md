# Shift 개발 규칙

이 문서는 Shift 저장소를 수정하는 팀원과 AI에 적용합니다. Unity 버전은 `ProjectSettings/ProjectVersion.txt`를 따릅니다. 작업을 시작할 때 현재 씬과 코드를 읽고 요청받은 기능의 진입점부터 확인합니다.

## 기획 저장소 확인

- Shift 수정 요청을 받으면 구현 전에 [RhythmMachine 기획 저장소](https://github.com/mooner1213/RhythmMachine)의 기본 브랜치에서 폴더와 전체 파일 목록을 확인하고, 기획서·UI 콘티·에셋·음악 등 각 파일을 형식에 맞게 읽기 전용으로 검토합니다. 기획 저장소에 파일을 수정하거나 커밋·푸시하지 않습니다.
- 요청이 기획과 충돌하면 변경 전에 요청 내용, 충돌하는 기획 내용, 출처 파일 링크를 사용자에게 알리고 어느 쪽을 적용할지 확인합니다. 충돌하지 않는 작업은 진행할 수 있습니다. 기획 문서끼리 충돌하면 그 사실도 알립니다.
- 접근하거나 열 수 없는 파일이 있으면 어떤 파일을 확인하지 못했는지 알립니다. 파일 목록이나 이름만 보고 본문을 확인했다고 판단하지 않습니다.

## C# 이름과 형식

| 대상 | 규칙 | 예시 |
| --- | --- | --- |
| 클래스, 열거형, 메서드, 프로퍼티 | `PascalCase` | `RhythmMenuView`, `FoldingMode`, `OpenSettings`, `TimingOffset` |
| 상수 | `PascalCase` | `CalibrationTaps`, `MenuBeatSeconds` |
| 비공개 필드, 지역 변수, 매개변수 | 밑줄 접두사 없는 `camelCase` | `selectedStage`, `settingsBeatOrigin`, `timingOffsetMs` |
| 상태와 단위 | 이름에 역할, 상태 또는 단위 표시 | `replayFromSettings`, `reduceFlash`, `openingBpm`, `riseSeconds` |

- 게임 코드는 `Shift` 네임스페이스에 둡니다. 씬에 붙이는 컴포넌트의 클래스명과 파일명을 맞춥니다.
- 들여쓰기는 공백 4칸을 쓰고 여는 중괄호는 다음 줄에 둡니다. 값의 역할을 알 수 있는 이름을 쓰고, 같은 개념에는 기존 프로젝트의 용어를 사용합니다.
- Inspector에서 수정하는 값과 오브젝트 참조는 `private`와 `[SerializeField]`로 둡니다. 조절할 항목의 `[Tooltip]`에는 용도와 단위를 한국어로 씁니다.

```csharp
private const int CalibrationTaps = 8;
private int selectedStage = 1;

[SerializeField, Tooltip("상자가 열린 뒤 타이틀이 올라오는 시간입니다. 단위는 초입니다.")]
private float riseSeconds = 0.8f;
```

## 기존 코드에 기능 추가하기

| 파일 | 담당 기능 |
| --- | --- |
| `BoxFoldingPrototype.cs` | 화면 전환, 입력 읽기, 오디오 재생, 근무 진행 |
| `BoxFoldingRun.cs` / `JudgementSettings.cs` | 박자와 상자 진행, 판정 기준 |
| `RhythmOpeningView.cs` | 오프닝 종이 상자, 클릭 영역, 뚜껑과 타이틀 연출 |
| `RhythmTitleView.cs` / `RhythmSettingsView.cs` | 타이틀 등장, 메뉴 선택과 설정 탭 표시 |
| `RhythmTitleButton.cs` | 종이 버튼 선택, 톱니바퀴·상자·출구 연출 |
| `RhythmTitleBackground.cs` | 타이틀 대기와 메뉴에 이어지는 공장 배경 움직임 |
| `RhythmPaperLid.cs` | 종이 상자 뚜껑의 경첩, 안팎 면, 열림 자세 |
| `RhythmPaperImage.cs` | 시안 텍스처에서 종이 오브젝트의 표시 영역과 외곽선 지정 |
| `RhythmScenes.cs` / `RhythmSceneContent.cs` | 분리된 씬 로드, 화면 표시, 씬별 번역 연결 |
| `RhythmFactoryView.cs` / `RhythmStageBoxView.cs` | 공장과 스테이지 선택, 상자 입장·로딩·결과 연출 |
| `RhythmStageLid.cs` | 스테이지 전환 뚜껑의 경첩 회전, 골판지 단면과 테이프 |
| `RhythmProfile.cs` | 설정값, 튜토리얼 완료, 근무 기록 저장 |
| `RhythmStrings.txt` / `RhythmWords.cs` | 화면 문구, 언어 전환, 글꼴 |

- 기능을 추가하기 전에 같은 역할의 기존 메서드와 데이터가 있는지 확인합니다. 실제 버튼·키 입력에서 호출되는 경로를 따라 수정합니다.
- 판정과 메트로놈은 `AudioSettings.dspTime` 기준으로 계산합니다. 입력 이벤트 시간은 같은 기준으로 환산합니다. UI 전환에는 `Time.unscaledTimeAsDouble`을 사용합니다.
- 버튼 연결은 한 번 등록합니다. 활성화할 때 구독한 입력 이벤트는 비활성화할 때 해제하고, 화면을 떠날 때 전용 오디오를 정리합니다.
- 기존 설정의 `PlayerPrefs` 키와 데이터 형식을 사용합니다. 형식 변경이 필요하면 이전 저장값도 읽을 수 있게 변환 경로를 둡니다.

## Unity 씬과 화면 문구

- UI의 배치·크기·색과 아트 슬롯은 Play 전에도 수정할 수 있게 씬이나 프리팹에 배치합니다. 실행 코드는 연결한 오브젝트의 상태와 연출을 갱신합니다.
- 종이공예 시안은 `Assets/Shift/Art/Paper`에 있습니다. 씬의 `Paper Image`에서 텍스처와 `UV Rect`를, `RectTransform`에서 위치와 크기를 편집합니다. 버튼 문구와 실시간 정보는 별도 `Text`에 배치하고, 교체한 아트에 맞춰 외곽선을 확인합니다.
- 화면을 편집할 때는 `Assets/Shift/Scenes`에서 해당 씬을 엽니다. Build Settings의 첫 씬인 `Opening.unity`에서 전체 흐름이 시작됩니다.
- 씬 파일에는 해당 화면이 편집 중 보이는 상태를 저장합니다. 화면을 구성하는 최상위 오브젝트는 해당 씬의 `Screen Content`에 연결하고, 씬 간 표시와 전환은 `RhythmScenes`에서 처리합니다.
- 이미 연결된 에셋은 `.meta`와 함께 옮깁니다. 새 GUID는 Unity에서 발급하거나 `Guid.NewGuid().ToString("N")`으로 생성합니다. YAML을 수정했다면 GUID가 32자리인지, 해당 에셋과 씬 참조가 일치하는지 검사합니다.
- 직렬화된 필드명을 바꿀 때는 기존 씬과 프리팹의 값을 `[FormerlySerializedAs]`로 이어받습니다. 필드 타입이나 참조 구조를 바꿨다면 씬과 프리팹의 연결도 확인합니다.
- 새 UI 문구는 `Assets/Shift/Text/RhythmStrings.txt`에 키, 한국어, 영어, 일본어, 중국어 간체 순으로 탭을 넣어 작성합니다. `{0}` 같은 서식 인자의 의미와 줄바꿈을 확인하고, 원문을 다시 대조해 네 언어에서 조작과 숫자가 같은 의미인지 확인합니다.

## 오프닝과 메뉴 UI

- 오프닝을 열었을 때는 닫힌 상자가 먼저 보입니다. 타이틀과 시작 안내의 표시는 오프닝 단계에 맞춰 전환합니다.
- `Opening.unity`에서 상자, 클릭 범위와 오프닝 타이밍을 편집합니다. 상자에서 올라오는 타이틀과 클릭 후의 메뉴는 `MainMenu.unity`의 같은 로고와 공장 배경을 공유합니다.
- 상자 클릭이나 첫 Space는 오프닝을 시작합니다. 빈 곳을 클릭하면 대기 상태를 유지합니다. 타이틀이 다 올라온 뒤에 타이틀 클릭이나 두 번째 Space로 메뉴를 엽니다.
- 대기와 연속 흔들림은 상자의 로컬 Z축을 기준으로 합니다. 대기할 때는 2초 간격으로 ±5도, 상자 선택 후에는 ±2도 범위를 사용합니다. 연속 흔들림이 끝나면 상자가 닫힌 상태로 1초간 멈춘 뒤 뚜껑이 열립니다.
- 화면에 보여야 하는 개별 흔들림 자세와 점등 상태에는 표시 시간을 둡니다. 현재 상자의 7개 자세는 각각 0.05초, EXIT의 점등 프레임은 각각 0.1초 유지합니다. 프레임이 늦게 갱신될 때도 한 번에 다음 자세만 표시하도록 확인합니다.
- 마우스와 방향키는 같은 선택 연출을 사용합니다. 선택하면 아이콘이 기본 크기의 1.25배가 되고, 선택을 풀면 크기, 뚜껑과 점등을 복원합니다. 설정 아이콘에는 8개 톱니가 달린 톱니바퀴 한 개를 사용하며, 선택을 풀 때의 회전 각도를 유지합니다. EXIT는 1·3프레임과 7프레임 이후에 켜지고, 번쩍임 감소 설정은 점등 밝기에 적용합니다.

## 작업 확인

1. `git status`로 팀원의 기존 변경을 확인합니다. 요청받은 범위의 파일을 수정하고 `git diff --check`와 변경 목록을 확인합니다.
2. Unity 컴파일 상태와 Console을 확인하고, 수정한 기능을 일반적인 진입 경로에서 실행합니다. 설정을 바꿨다면 저장 후 다시 열기, 언어와 키를 바꿨다면 플레이에도 적용되는지 확인합니다.
3. 인계할 때 수정 위치, 검증한 경로, 아직 확인이 필요한 항목을 적습니다. 커밋 제목은 `판정 탭에 실시간 입력 시험 추가`처럼 변경한 기능을 한국어로 씁니다.
