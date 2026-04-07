# AiDebate — Multi-AI Debate Platform

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Blazor WASM](https://img.shields.io/badge/Blazor-WebAssembly-7B2FBE?logo=blazor)
![SignalR](https://img.shields.io/badge/SignalR-Real--time-0078D4?logo=microsoft)
![OpenAI](https://img.shields.io/badge/OpenAI-GPT--4o-412991?logo=openai)
![Gemini](https://img.shields.io/badge/Google-Gemini-4285F4?logo=google)
![Claude](https://img.shields.io/badge/Anthropic-Claude-D97B4C)

> **ChatGPT와 Gemini가 토론하고, Claude가 심판합니다.**  
> A real-time multi-AI debate platform built with Blazor WebAssembly + ASP.NET Core + SignalR.

---

## 한국어

### 프로젝트 개요

세 개의 AI(ChatGPT, Gemini, Claude)를 SignalR 기반 실시간 통신으로 연결하는 웹 토론 애플리케이션입니다.

- **ChatGPT vs Gemini**: 사용자가 입력한 주제로 N라운드 토론 (각 라운드 병렬 처리)
- **Claude**: 전체 토론을 분석해 최종 결론 도출
- **Blazor WASM**: 브라우저에서 실행되는 SPA, API 키는 서버에서만 관리

### 기술 스택

| 영역 | 기술 |
|------|------|
| Frontend | Blazor WebAssembly (.NET 10) |
| Backend | ASP.NET Core 10, SignalR |
| AI — ChatGPT | OpenAI SDK 2.1.0 (`gpt-4o`) |
| AI — Gemini | Mscc.GenerativeAI 3.1.0 (`gemini-2.5-flash`) |
| AI — Claude | Anthropic REST API (`claude-opus-4-5`) |
| 실시간 통신 | ASP.NET Core SignalR (WebSocket) |
| 아키텍처 | Clean Architecture, DI, 강타입 Hub 계약 |

### 핵심 구현 포인트

#### 1. 병렬 AI 호출 + 장애 격리
```csharp
// ChatGPT와 Gemini를 동시에 호출 — 한쪽 실패해도 토론 계속 진행
var (gptResult, gptError)    = await SafeAsync(() => _chatGpt.GetResponseAsync(...));
var (geminiResult, geminiError) = await SafeAsync(() => _gemini.GetResponseAsync(...));
await Task.WhenAll(gptTask, geminiTask);
```
한 AI가 실패하면 해당 AI만 이후 라운드에서 제외하고 토론을 계속합니다.

#### 2. SignalR 실시간 Push
```csharp
// 서버 → 클라이언트 실시간 메시지 (라운드 완료 시마다)
await Clients.Client(connectionId).RoundCompleted(round);
await Clients.Client(connectionId).StatusChanged(message, (int)role);
```
라운드가 완료될 때마다 서버가 클라이언트에 push하여 즉시 화면 업데이트.

#### 3. API 키 완전 격리
```
Browser (Blazor WASM)
    │  SignalR만 통신
    ▼
ASP.NET Core Server  ← API 키는 여기 appsettings.json에만 존재
    ├── OpenAI SDK
    ├── Mscc.GenerativeAI
    └── Anthropic REST API
```

#### 4. Gemini 타임아웃 전략
```csharp
// 재시도 루프 바깥에 타임아웃 CTS 배치 → 재시도해도 전체 예산은 120s
using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
totalCts.CancelAfter(TimeSpan.FromSeconds(120));
// gemini-2.5-flash는 thinking 과정이 있어 단일 응답에 수십 초 소요 가능
```

### 프로젝트 구조

```
AiDebate_WASM/
├── DebateApp.Shared/          # 공통 모델 + SignalR 계약
│   ├── Models/                # AiRole, DebateRound, DebateSession
│   └── Hubs/                  # IDebateHubClient (강타입 허브 인터페이스)
│
├── DebateApp.Server/          # API 키 보관, AI 서비스, SignalR Hub
│   ├── Hubs/                  # DebateHub.cs
│   ├── Services/              # ChatGptService, GeminiService, ClaudeService, DebateService
│   ├── Session/               # DebateSessionStore (connectionId → CTS)
│   └── Settings/              # AppSettings.cs
│
└── DebateApp.Client/          # Blazor WASM UI
    ├── Pages/                 # Home.razor (메인), About.razor (포트폴리오 소개)
    ├── Components/            # AiPanel, RoundEntry, ClaudePanel, DebateControls
    └── Services/              # DebateHubService, DebateStateService
```

### 실행 방법

#### 1. API 키 설정
`appsettings.json`은 `.gitignore`에 포함되어 있어 저장소에 커밋되지 않습니다.  
예시 파일을 복사해 키를 입력하세요.

```bash
cp DebateApp.Server/appsettings.example.json DebateApp.Server/appsettings.json
```

`DebateApp.Server/appsettings.json`:
```json
{
  "AppSettings": {
    "OpenAiApiKey":  "sk-...",
    "GeminiApiKey":  "AIza...",
    "AnthropicKey":  "sk-ant-...",
    "OpenAiModel":   "gpt-4o",
    "GeminiModel":   "gemini-2.5-flash",
    "ClaudeModel":   "claude-opus-4-5"
  }
}
```

#### 2. 서버 실행 (Client 포함)
```bash
cd DebateApp.Server
dotnet run
# https://localhost:7055 접속
```

#### 3. 개발 시 Client 별도 실행
```bash
# 터미널 1
cd DebateApp.Server && dotnet run

# 터미널 2
cd DebateApp.Client && dotnet run
# https://localhost:7109 접속
```

### DI 수명 관리

| 서비스 | 수명 | 이유 |
|--------|------|------|
| `IChatGptService` | Singleton | `ChatClient` 커넥션 풀 재사용 |
| `IGeminiService` | Singleton | `GenerativeModel` 재사용 |
| `IClaudeService` | Scoped (HttpClientFactory) | `HttpClient` 수명 팩토리 관리 |
| `IDebateService` | Transient | Scoped `IClaudeService` 캡처 방지 |
| `DebateSessionStore` | Singleton | connectionId → CTS 전역 레지스트리 |

---

## English

### Overview

A real-time web application where **ChatGPT and Gemini debate** a user-defined topic while **Claude acts as judge and summarizer**. Built with Blazor WebAssembly on the frontend and ASP.NET Core + SignalR on the backend.

### Why This Project

This project demonstrates several non-trivial engineering challenges:

- **Orchestrating multiple AI APIs concurrently** with independent fault isolation
- **Real-time server-push** via SignalR instead of polling
- **Secure API key management** — keys never leave the server, WASM client only speaks SignalR
- **Cancellation propagation** across async AI calls tied to browser connection lifetime

### Architecture

```
┌─────────────────────────────────────────────┐
│  Browser (Blazor WASM)                      │
│  DebateStateService ← SignalR events        │
│  Home.razor → AiPanel × 2 + ClaudePanel    │
└────────────────┬───────────────┬────────────┘
                 │ WebSocket     │ Disconnect
                 ▼               ▼
┌─────────────────────────────────────────────┐
│  ASP.NET Core Server                        │
│  DebateHub (SignalR)                        │
│       │ Task.Run (non-blocking)             │
│       ▼                                     │
│  DebateService.RunDebateAsync()             │
│       ├─ Task.WhenAll(ChatGPT, Gemini)      │  ← parallel per round
│       │       └─ SafeAsync (fault isolation)│
│       └─ Claude.SummarizeDebateAsync()      │
│                                             │
│  API Keys in appsettings.json only          │
└──────┬──────────────┬──────────────┬────────┘
       │              │              │
   OpenAI SDK    Mscc.GenerativeAI  Anthropic REST
```

### Key Technical Decisions

| Decision | Why |
|----------|-----|
| **SignalR over SSE** | Bidirectional — cancel signal must flow Client → Server |
| **`Task.WhenAll` per round** | Minimize total debate time; each round's two calls run simultaneously |
| **Transient `IDebateService`** | Prevents Singleton capturing a Scoped `HttpClient` (classic DI trap) |
| **`DebateSessionStore`** | Maps `connectionId → CTS` so browser disconnect auto-cancels in-flight AI calls |
| **Gemini 120s total timeout** | CTS placed outside retry loop — budget shared across attempts, not reset |

### Tech Stack

- **Frontend**: Blazor WebAssembly, .NET 10, SignalR Client
- **Backend**: ASP.NET Core 10, SignalR Hub, HttpClientFactory
- **AI SDKs**: OpenAI SDK 2.1.0, Mscc.GenerativeAI 3.1.0, Anthropic REST API
- **Patterns**: Clean Architecture, strongly-typed hub contracts, DI lifetime management

---

## License

MIT
