# AiDebate — Architecture Document

> WPF (.NET 10) 기반 다중 AI 토론 애플리케이션 아키텍처 문서

---

## 1. 폴더/파일 구조

```
AiDebate/
│
├── App.xaml                        # WPF 애플리케이션 진입점 (XAML)
├── App.xaml.cs                     # DI 컨테이너 구성, MainWindow 초기화
├── AssemblyInfo.cs                 # 어셈블리 메타데이터
├── AiDebate.csproj                 # 프로젝트 파일 (.NET 10, WPF)
├── appsettings.json                # API 키 및 모델 설정 (런타임 복사)
│
├── Converters/
│   ├── BoolToVisibilityConverter.cs         # bool → Visibility.Visible/Collapsed
│   └── InverseBoolToVisibilityConverter.cs  # bool → Visibility.Collapsed/Visible (반전)
│
├── Helpers/
│   └── AppSettings.cs              # appsettings.json 바인딩 POCO
│
├── Models/
│   ├── AiRole.cs                   # AI 역할 열거형 (ChatGpt, Gemini, Claude)
│   ├── DebateRound.cs              # 단일 라운드 데이터 (양측 답변 + 오류)
│   └── DebateSession.cs            # 전체 토론 세션 (라운드 목록 + Claude 결론)
│
├── Services/
│   ├── Interfaces/
│   │   ├── IChatGptService.cs      # ChatGPT 서비스 계약
│   │   ├── IGeminiService.cs       # Gemini 서비스 계약
│   │   ├── IClaudeService.cs       # Claude 서비스 계약
│   │   └── IDebateService.cs       # 토론 오케스트레이션 계약
│   │
│   ├── ChatGptService.cs           # OpenAI SDK 기반 구현체
│   ├── GeminiService.cs            # Mscc.GenerativeAI SDK 기반 구현체
│   ├── ClaudeService.cs            # Anthropic REST API 직접 호출 구현체
│   └── DebateService.cs            # 토론 흐름 오케스트레이션
│
├── ViewModels/
│   ├── Base/
│   │   └── ViewModelBase.cs        # ObservableObject 상속 기반 클래스
│   ├── AiPanelViewModel.cs         # AI 패널 상태 (로딩, 탈락, 라운드 목록)
│   ├── DebateRoundViewModel.cs     # 라운드 카드 상태 (로딩/결과/오류)
│   └── MainViewModel.cs            # 토론 전체 제어, 커맨드, 콜백 처리
│
└── Views/
    ├── Controls/
    │   ├── AiPanel.xaml / .cs      # AI별 패널 UserControl
    │   └── RoundEntry.xaml / .cs   # 라운드 카드 UserControl
    ├── MainWindow.xaml             # 메인 레이아웃
    └── MainWindow.xaml.cs          # 라운드 수 ComboBox 코드비하인드
```

---

## 2. 인터페이스 목록

### `IChatGptService`
```csharp
Task<string> GetResponseAsync(
    string question,        // 토론 주제
    int roundNumber,        // 현재 라운드 번호
    string? opponentPrev,   // 상대방(Gemini) 직전 답변 (Round 1이면 null)
    CancellationToken ct = default);
```

### `IGeminiService`
```csharp
Task<string> GetResponseAsync(
    string question,        // 토론 주제
    int roundNumber,        // 현재 라운드 번호
    string? opponentPrev,   // 상대방(ChatGPT) 직전 답변 (Round 1이면 null)
    CancellationToken ct = default);
```

### `IClaudeService`
```csharp
Task<string> SummarizeDebateAsync(
    string question,            // 원래 토론 주제
    List<DebateRound> rounds,   // 전체 라운드 데이터
    CancellationToken ct = default);
```

### `IDebateService`
```csharp
Task<DebateSession> RunDebateAsync(
    string question,                    // 토론 주제
    int roundCount,                     // 총 라운드 수
    Action<DebateRound>? onRoundCompleted = null,   // 라운드 완료 콜백
    Action<string, AiRole>? onStatusChanged = null, // 상태 변경 콜백
    CancellationToken ct = default);
```

---

## 3. 데이터 모델

### `AiRole` (열거형)
```csharp
public enum AiRole { ChatGpt, Gemini, Claude }
```

### `DebateRound`
```csharp
public class DebateRound
{
    public int     RoundNumber     { get; init; }       // 라운드 번호 (1부터)
    public string  ChatGptResponse { get; set; }        // ChatGPT 답변 (오류 시 Empty)
    public string  GeminiResponse  { get; set; }        // Gemini 답변 (오류 시 Empty)
    public string? ChatGptError    { get; set; }        // null=성공, 값=오류 메시지
    public string? GeminiError     { get; set; }        // null=성공, 값=오류 메시지
    public bool    IsComplete      { get; set; }        // 라운드 완료 여부
}
```

### `DebateSession`
```csharp
public class DebateSession
{
    public Guid              Id            { get; init; }  // 세션 고유 ID
    public string            Question      { get; init; }  // 토론 주제
    public int               TotalRounds   { get; init; }  // 총 라운드 수
    public List<DebateRound> Rounds        { get; init; }  // 완료된 라운드 목록
    public string            ClaudeSummary { get; set; }   // Claude 최종 결론
    public string?           ClaudeError   { get; set; }   // Claude 오류 (null=성공)
    public DateTime          StartedAt     { get; init; }  // 세션 시작 시각 (UTC)
}
```

### `AppSettings`
```csharp
public class AppSettings
{
    public string OpenAiApiKey { get; init; }   // OpenAI API 키
    public string GeminiApiKey { get; init; }   // Google AI API 키
    public string AnthropicKey { get; init; }   // Anthropic API 키
    public string OpenAiModel  { get; init; }   // 기본값: "gpt-4o"
    public string GeminiModel  { get; init; }   // 기본값: "gemini-1.5-pro"
    public string ClaudeModel  { get; init; }   // 기본값: "claude-opus-4-5"
}
```

---

## 4. 각 클래스 역할 및 주요 메서드

### `App` (App.xaml.cs)

DI 컨테이너를 구성하고 MainWindow를 초기화하는 WPF 진입점.

```csharp
// 서비스 등록 (OnStartup)
services.AddSingleton(settings);                          // AppSettings
services.AddSingleton<IChatGptService, ChatGptService>(); // OpenAI SDK 싱글턴
services.AddSingleton<IGeminiService,  GeminiService>();  // Gemini SDK 싱글턴
services.AddHttpClient<IClaudeService, ClaudeService>();  // HttpClient 팩토리 관리
services.AddTransient<IDebateService,  DebateService>();  // 매 토론마다 새 인스턴스
services.AddTransient<MainViewModel>();
```

> `IDebateService`를 Transient로 등록한 이유: Singleton으로 등록하면 Transient인 `IClaudeService`를 캡처해 `HttpClient` 수명 문제가 발생하기 때문.

---

### `ChatGptService`

| 멤버 | 설명 |
|------|------|
| `ChatClient _client` | OpenAI SDK의 채팅 클라이언트 (모델명 + API 키로 초기화) |
| `const int TimeoutSeconds = 30` | 요청당 타임아웃 |
| `GetResponseAsync(...)` | 메시지 빌드 → 재시도 루프 → API 호출 |
| `BuildMessages(question, round, opponentPrev)` | Round 1: 오프닝 / Round 2+: 반박 메시지 구성 |

**재시도 전략**: 최대 2회, 초기 지연 500ms → 1000ms (exponential backoff)  
**타임아웃**: 시도마다 30초 linked CTS (사용자 취소와 분리)  
**오류 변환**: `ClientResultException` → `InvalidOperationException("[ChatGPT] HTTP {코드}\n{서버 원문}")`

---

### `GeminiService`

| 멤버 | 설명 |
|------|------|
| `GenerativeModel _model` | Mscc.GenerativeAI SDK 모델 인스턴스 |
| `const int TimeoutSeconds = 120` | **전체 시도** 합산 타임아웃 (thinking model 대응) |
| `GetResponseAsync(...)` | 프롬프트 빌드 → 재시도 루프 → GenerateContent 호출 |
| `BuildPrompt(question, round, opponentPrev)` | Round 1: 오프닝 / Round 2+: 반박 프롬프트 |

**타임아웃 전략 (중요)**:  
`gemini-2.5-flash`는 추론 과정이 있어 단일 응답에 수십 초 소요 가능.  
CTS를 루프 **바깥**에 배치해 재시도 시에도 타임아웃이 초기화되지 않음.

```
루프 바깥: totalTimeout (120s)  ← 전체 예산
  └─ 시도 1 → 시도 2 → 시도 3  (각 시도가 남은 예산 공유)
```

**API 버전**: `GoogleAI(apiVersion: "v1beta")` — SDK 기본값이 구형 엔드포인트를 사용하므로 명시 지정 필요.

---

### `ClaudeService`

| 멤버 | 설명 |
|------|------|
| `HttpClient _http` | IHttpClientFactory가 관리하는 클라이언트 |
| `const string ApiUrl` | `https://api.anthropic.com/v1/messages` |
| `SummarizeDebateAsync(...)` | 트랜스크립트 빌드 → POST → 응답 역직렬화 |
| `BuildTranscript(question, rounds)` | 모든 라운드 대화를 중재자 프롬프트로 조합 |

**오류 처리**: `response.IsSuccessStatusCode`가 false일 때 응답 본문 전체(`ReadAsStringAsync`)를 오류 메시지에 포함.  
**내부 DTO**: `AnthropicResponse { List<AnthropicContent> Content }` / `AnthropicContent { string? Text }`

---

### `DebateService`

토론 전체 흐름을 제어하는 오케스트레이터.

| 메서드 | 역할 |
|--------|------|
| `RunDebateAsync(...)` | 라운드 루프 실행, Claude 취합 |
| `SafeAsync(Func<Task<string>>, ct)` | AI 호출을 `(result, error)` 튜플로 래핑 — 예외를 삼켜 오류 격리 |
| `NotifyStatus(message, role, handler)` | 상태 콜백 안전 호출 |

---

### `MainViewModel`

| 멤버 | 설명 |
|------|------|
| `[ObservableProperty] string Question` | 토론 주제 입력 바인딩 |
| `[ObservableProperty] int RoundCount` | 라운드 수 (1~5) |
| `[ObservableProperty] bool IsDebating` | 토론 진행 중 여부 |
| `[ObservableProperty] bool ClaudeLoading` | Claude 로딩 상태 |
| `[ObservableProperty] string ClaudeStatus` | Claude 상태 텍스트 |
| `[ObservableProperty] string ClaudeSummary` | Claude 결론 텍스트 |
| `[ObservableProperty] string ClaudeError` | Claude 오류 메시지 |
| `[ObservableProperty] string ErrorMessage` | 치명적 오류 (양측 모두 실패 등) |
| `AiPanelViewModel ChatGptPanel` | ChatGPT 패널 VM |
| `AiPanelViewModel GeminiPanel` | Gemini 패널 VM |
| `CancellationTokenSource? _cts` | 토론 취소용 CTS |
| `[RelayCommand] StartDebateAsync()` | 토론 시작 커맨드 (`CanExecute`: `!IsDebating && !string.IsNullOrWhiteSpace(Question)`) |
| `[RelayCommand] CancelDebate()` | 토론 취소 커맨드 |
| `OnRoundCompleted(DebateRound)` | 라운드 완료 콜백 → VM 업데이트 |
| `OnStatusChanged(string, AiRole)` | 상태 변경 콜백 → 패널 상태 업데이트 |
| `ResetState()` | 토론 시작 전 모든 상태 초기화 |
| `GetOrCreate(panel, roundNumber)` | 패널에서 라운드 VM 조회 또는 생성 |
| `RunOnUi(Action)` | Dispatcher.Invoke로 UI 스레드 안전 실행 |

---

### `AiPanelViewModel`

```csharp
public string Title { get; init; }                              // "ChatGPT" 또는 "Gemini"
[ObservableProperty] bool   IsLoading     = false;             // 로딩 스피너 표시
[ObservableProperty] string StatusText    = string.Empty;      // 헤더 우측 상태 텍스트
[ObservableProperty] bool   HasFailed     = false;             // AI 탈락 여부
[ObservableProperty] string FailureReason = string.Empty;      // 최초 실패 이유
ObservableCollection<DebateRoundViewModel> Rounds              // 라운드 카드 목록
```

---

### `DebateRoundViewModel`

```csharp
public int RoundNumber { get; init; }                   // 라운드 번호
[ObservableProperty] string Text      = string.Empty;  // 정상 답변 텍스트
[ObservableProperty] bool   IsLoading = true;          // 로딩 중 (기본값 true)
[ObservableProperty] bool   HasError  = false;         // 오류 상태
[ObservableProperty] string ErrorText = string.Empty;  // 오류 메시지

void SetResult(string text)   // 성공: Text 설정, IsLoading=false, HasError=false
void SetError(string error)   // 실패: ErrorText 설정, HasError=true, IsLoading=false
```

---

### `ViewModelBase`
```csharp
// CommunityToolkit.Mvvm의 ObservableObject를 상속
// [ObservableProperty], [RelayCommand] 소스 생성기 사용 가능하게 하는 기반 클래스
public abstract partial class ViewModelBase : ObservableObject { }
```

---

## 5. AI 서비스 호출 흐름

```
사용자: "토론 시작" 버튼 클릭
    │
    ▼
MainViewModel.StartDebateAsync()
    │  ResetState() — 이전 상태 초기화
    │  CancellationTokenSource 생성
    │
    ▼
DebateService.RunDebateAsync(question, roundCount, onRoundCompleted, onStatusChanged, ct)
    │
    ├─ for i = 1 to roundCount
    │   │
    │   ├─ [병렬] Task.WhenAll(
    │   │       gptTask  = SafeAsync(() => ChatGptService.GetResponseAsync(question, i, prevGeminiAnswer, ct))
    │   │       geminiTask = SafeAsync(() => GeminiService.GetResponseAsync(question, i, prevGptAnswer, ct))
    │   │   )
    │   │
    │   │   ┌─ ChatGptService.GetResponseAsync()
    │   │   │   BuildMessages() → CompleteChatAsync() [최대 3회 시도, 30s/시도]
    │   │   │   └─ 성공: return text
    │   │   │   └─ 429: retry (500ms → 1000ms)
    │   │   │   └─ 기타 오류: throw InvalidOperationException("[ChatGPT] HTTP N\n서버원문")
    │   │   │
    │   │   └─ GeminiService.GetResponseAsync()
    │   │       BuildPrompt() → GenerateContent() [최대 3회 시도, 총 120s]
    │   │       └─ 성공: return text
    │   │       └─ 429: retry (500ms → 1000ms)
    │   │       └─ 타임아웃: throw("[Gemini] 응답 시간 초과")
    │   │       └─ 기타 오류: throw InvalidOperationException("[Gemini] HTTP N\n서버원문")
    │   │
    │   ├─ SafeAsync가 예외 포착 → (null, errorMessage) 반환
    │   │
    │   ├─ 실패한 AI → gptActive/geminiActive = false
    │   │
    │   ├─ 둘 다 실패 → InvalidOperationException 발생 (토론 중단)
    │   │
    │   ├─ DebateRound 생성 → session.Rounds.Add()
    │   │
    │   └─ onRoundCompleted(round) 호출
    │           → MainViewModel.OnRoundCompleted()
    │               → UI 스레드에서 GetOrCreate() → SetResult() or SetError()
    │               → AiPanelViewModel.HasFailed = true (최초 실패 시)
    │
    └─ 모든 라운드 완료
        │
        ▼
    ClaudeService.SummarizeDebateAsync(question, rounds, ct)
        BuildTranscript() → PostAsJsonAsync() [최대 4회 시도, 60s]
        └─ 성공: session.ClaudeSummary = result
        └─ 실패: session.ClaudeError = errorMessage (토론 결과는 보존)
        │
        ▼
    MainViewModel: ClaudeSummary / ClaudeError 바인딩 업데이트
```

---

## 6. 토론 라운드 처리 로직 상세

### 장애 격리 (Fault Isolation)

```
gptActive = true, geminiActive = true  ← 초기값

Round 1:
  [병렬] gptTask, geminiTask 동시 실행
  결과: (gptResult="...", gptError=null), (geminiResult=null, geminiError="HTTP 429...")
  → geminiActive = false
  → DebateRound { GeminiError = "HTTP 429..." }
  → onRoundCompleted 호출

Round 2:
  gptTask = SafeAsync(...)        ← 활성
  geminiTask = Task.FromResult((null, null))  ← 비활성, 즉시 null 반환
  → ChatGPT만 호출됨

양측 모두 실패:
  → throw InvalidOperationException("둘 다 실패")
  → MainViewModel.ErrorMessage 표시
```

### 이전 답변 전달 (문맥 유지)

```
prevGptAnswer    = null (초기)
prevGeminiAnswer = null (초기)

Round 1 완료:
  gptResult="ChatGPT 오프닝"  → prevGptAnswer = "ChatGPT 오프닝"
  geminiResult="Gemini 오프닝" → prevGeminiAnswer = "Gemini 오프닝"

Round 2 호출:
  ChatGPT.GetResponseAsync(question, 2, opponentPrev=prevGeminiAnswer)
  Gemini.GetResponseAsync(question, 2,  opponentPrev=prevGptAnswer)

※ 실패한 AI의 prevAnswer는 갱신되지 않음 (성공 시에만 갱신)
```

### 상태 콜백 흐름

```
DebateService → onStatusChanged("Round N 진행 중...", AiRole.ChatGpt)
    → MainViewModel.OnStatusChanged()
        → ChatGptPanel.StatusText = "Round N 진행 중..."
        → ChatGptPanel.IsLoading  = true  (메시지에 "진행" 포함 여부로 판단)

라운드 완료 후:
    → onStatusChanged("Round N 완료", AiRole.ChatGpt)
        → ChatGptPanel.IsLoading = false

Claude 취합 중:
    → onStatusChanged("최종 결론 작성 중...", AiRole.Claude)
        → ClaudeLoading = true
```

---

## 7. ViewModel 구조 (계층 및 바인딩)

```
MainWindow
│  DataContext: MainViewModel
│
│  Bindings:
│  ├─ Question           → TextBox.Text
│  ├─ RoundCount         → (code-behind: RoundCountComboBox_SelectionChanged)
│  ├─ IsDebating         → CancelButton.Visibility (BoolToVis)
│  ├─ StartDebateCommand → StartButton.Command
│  ├─ CancelDebateCommand→ CancelButton.Command
│  ├─ ErrorMessage       → 오류 Border (DataTrigger: Value="" → Collapsed)
│  ├─ ClaudeLoading      → Claude 헤더 스피너 Visibility
│  ├─ ClaudeStatus       → Claude 헤더 상태 텍스트
│  ├─ ClaudeError        → Claude 오류 TextBox (DataTrigger: Value="" → Collapsed)
│  └─ ClaudeSummary      → Claude 결론 TextBox (DataTrigger: Value="" → Collapsed)
│
├─ AiPanel (DataContext: ChatGptPanel)
│   ├─ Title             → 헤더 TextBlock
│   ├─ IsLoading         → 헤더 스피너 Visibility
│   ├─ StatusText        → 헤더 상태 텍스트
│   ├─ HasFailed         → 헤더 배경색 (DataTrigger: true → 빨간색)
│   ├─ HasFailed         → "토론 제외됨" 배지 Visibility
│   └─ Rounds            → ItemsControl.ItemsSource
│       └─ RoundEntry (DataContext: DebateRoundViewModel)
│           ├─ RoundNumber → "Round N" TextBlock
│           ├─ IsLoading   → 로딩 스피너 Visibility
│           ├─ HasError    → 오류 StackPanel Visibility / 카드 배경색
│           ├─ ErrorText   → 오류 TextBox (복사 가능)
│           └─ Text        → 답변 TextBox (복사 가능)
│
└─ AiPanel (DataContext: GeminiPanel)
    └─ (ChatGptPanel과 동일한 구조)
```

### ViewModel 상속 구조

```
ObservableObject (CommunityToolkit.Mvvm)
    └─ ViewModelBase (abstract partial)
        ├─ MainViewModel (partial — [ObservableProperty], [RelayCommand] 소스 생성)
        ├─ AiPanelViewModel (partial)
        └─ DebateRoundViewModel (partial)
```

---

## 8. DI 컨테이너 구성

| 서비스 | 수명 | 이유 |
|--------|------|------|
| `AppSettings` | Singleton | 불변 설정값 |
| `IChatGptService` | Singleton | `ChatClient` 재사용 (커넥션 풀) |
| `IGeminiService` | Singleton | `GenerativeModel` 재사용 |
| `IClaudeService` | Scoped (HttpClientFactory) | `HttpClient` 수명을 팩토리가 관리 |
| `IDebateService` | Transient | Singleton이면 Scoped `IClaudeService` 캡처 문제 발생 |
| `MainViewModel` | Transient | 매번 새 인스턴스 (현재 단일 윈도우라 사실상 1회) |

---

## 9. 주요 NuGet 패키지

| 패키지 | 버전 | 용도 |
|--------|------|------|
| `CommunityToolkit.Mvvm` | 8.4.2 | `[ObservableProperty]`, `[RelayCommand]` 소스 생성 |
| `OpenAI` | 2.1.0 | ChatGPT API (`ChatClient`, `CompleteChatAsync`) |
| `Mscc.GenerativeAI` | 3.1.0 | Gemini API (`GoogleAI`, `GenerativeModel`, `GenerateContent`) |
| `Microsoft.Extensions.DependencyInjection` | 10.0.5 | DI 컨테이너 |
| `Microsoft.Extensions.Configuration.Json` | 10.0.5 | appsettings.json 로드 |
| `Microsoft.Extensions.Http` | 10.0.5 | `IHttpClientFactory` (Claude용) |

---

## 10. UI 상태 전이

### RoundEntry 카드

```
IsLoading=true, HasError=false
    → 로딩 스피너 표시, 답변/오류 숨김

IsLoading=false, HasError=false, Text≠""
    → 답변 TextBox 표시 (복사 가능)

IsLoading=false, HasError=true
    → 오류 TextBox 표시 (복사 가능), 카드 배경 빨간색
```

### AiPanel 헤더

```
HasFailed=false → 파란 배경 (#4A90D9)
HasFailed=true  → 빨간 배경 (#C0392B) + "토론 제외됨" 배지
```

### Claude 결론 패널

```
ClaudeLoading=true              → 스피너 표시
ClaudeLoading=false, ClaudeSummary="", ClaudeError=""
                                → "토론이 완료되면..." 안내 텍스트
ClaudeSummary≠""                → 결론 TextBox 표시
ClaudeError≠""                  → 오류 Border + TextBox 표시
```
