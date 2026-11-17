# Shift 개발 규칙

이 문서는 Shift 저장소를 수정하는 팀원과 AI에 적용합니다. Unity 버전은 `ProjectSettings/ProjectVersion.txt`를 따릅니다. 작업을 시작할 때 현재 씬과 코드를 읽고 요청받은 기능의 진입점부터 확인합니다.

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
| `RhythmMenuView.cs` / `RhythmTitleView.cs` | 메뉴와 설정 표시, 오프닝과 타이틀 연출 |
| `RhythmProfile.cs` | 설정값, 튜토리얼 완료, 근무 기록 저장 |
| `RhythmStrings.txt` / `RhythmWords.cs` | 화면 문구, 언어 전환, 글꼴 |

- 기능을 추가하기 전에 같은 역할의 기존 메서드와 데이터가 있는지 확인합니다. 실제 버튼·키 입력에서 호출되는 경로를 따라 수정합니다.
- 판정과 메트로놈은 `AudioSettings.dspTime` 기준으로 계산합니다. 입력 이벤트 시간은 같은 기준으로 환산합니다. UI 전환에는 `Time.unscaledTimeAsDouble`을 사용합니다.
- 버튼 연결은 한 번 등록합니다. 활성화할 때 구독한 입력 이벤트는 비활성화할 때 해제하고, 화면을 떠날 때 전용 오디오를 정리합니다.
- 기존 설정의 `PlayerPrefs` 키와 데이터 형식을 사용합니다. 형식 변경이 필요하면 이전 저장값도 읽을 수 있게 변환 경로를 둡니다.

## Unity 씬과 화면 문구

- UI의 배치·크기·색과 아트 슬롯은 Play 전에도 수정할 수 있게 씬이나 프리팹에 배치합니다. 실행 코드는 연결한 오브젝트의 상태와 연출을 갱신합니다.
- 이미 연결된 에셋은 `.meta`와 함께 옮깁니다. 새 GUID는 Unity에서 발급하거나 `Guid.NewGuid().ToString("N")`으로 생성합니다. YAML을 수정했다면 GUID가 32자리인지, 해당 에셋과 씬 참조가 일치하는지 검사합니다.
- 직렬화된 필드명을 바꿀 때는 기존 씬과 프리팹의 값을 `[FormerlySerializedAs]`로 이어받습니다. 필드 타입이나 참조 구조를 바꿨다면 씬과 프리팹의 연결도 확인합니다.
- 새 UI 문구는 `Assets/Shift/Text/RhythmStrings.txt`에 키, 한국어, 영어, 일본어, 중국어 간체 순으로 탭을 넣어 작성합니다. `{0}` 같은 서식 인자의 의미와 줄바꿈을 확인하고, 원문을 다시 대조해 네 언어에서 조작과 숫자가 같은 의미인지 확인합니다.

## 작업 확인

1. `git status`로 팀원의 기존 변경을 확인합니다. 요청받은 범위의 파일을 수정하고 `git diff --check`와 변경 목록을 확인합니다.
2. Unity 컴파일 상태와 Console을 확인하고, 수정한 기능을 일반적인 진입 경로에서 실행합니다. 설정을 바꿨다면 저장 후 다시 열기, 언어와 키를 바꿨다면 플레이에도 적용되는지 확인합니다.
3. 인계할 때 수정 위치, 검증한 경로, 아직 확인이 필요한 항목을 적습니다. 커밋 제목은 `판정 탭에 실시간 입력 시험 추가`처럼 변경한 기능을 한국어로 씁니다.
