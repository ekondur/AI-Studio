# AI Studio

[![Codacy Badge](https://app.codacy.com/project/badge/Grade/400ac43e51b04f3fb2f335c1688b8d4b)](https://app.codacy.com/gh/ekondur/AI-Studio/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_grade)

AI Studio is a Visual Studio 2022, 2026 extension that adds AI-assisted code generation, refactoring, documentation, testing, and security analysis to the IDE directly from the context menu.

- [Download from Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=ekondur.AI-Studio)
- [Report an issue or request a feature](https://github.com/ekondur/AI-Studio/issues)

![AI Studio commands in the Visual Studio editor context menu, with New Chat first, followed by coding and Git commands](docs/images/editor-menu.png)

## Table of Contents

- [Highlights](#highlights)
- [Requirements](#requirements)
- [Installation](#installation)
- [Quick Start](#quick-start)
- [Provider Setup](#provider-setup)
- [Review requests and protect sensitive data](#review-requests-and-protect-sensitive-data)
- [Chat history and models](#chat-history-and-models)
- [Command Cheat Sheet](#command-cheat-sheet)
- [Feature Walkthrough](#feature-walkthrough)
- [Configuration](#configuration)
- [Advanced Customization](#advanced-customization)
- [Troubleshooting and Feedback](#troubleshooting-and-feedback)
- [License](#license)

## Highlights

- Seamless right-click workflow across C#, XAML, and most text-based files inside Visual Studio.
- Supports **OpenAI**, **Azure AI**, **Anthropic (Claude)**, and **Ollama** (local or cloud) — switch provider from the Options page.
- Generates or updates code while preserving formatting, documentation, and project conventions.
- Built-in commands for documentation, explanations, security review, and unit test creation keep teams in flow.
- Integrated Output tool window supports follow-up chat, a dedicated New Chat command, and smooth streaming updates without focus jumps.

## Requirements

- Visual Studio 2022 17.10 or later with the VSIX extension workload installed. The extension uses the host's Roslyn 4.10+ workspace APIs for dependency analysis.
- An API key for your chosen provider (not required for local Ollama) with network access from the IDE.
- .NET Framework 4.8 SDK (installed with Visual Studio) for local builds.

## Installation

### Marketplace (recommended)

1. Open Visual Studio and choose `Extensions > Manage Extensions`.
2. Search for **AI Studio**.
3. Click **Download** and restart Visual Studio to complete the installation.

### Build from source

1. Clone or fork this repository.
2. Open `AI Studio.sln` in Visual Studio 2022.
3. Build the solution in `Release` mode.
4. Double-click the generated `.vsix` under `bin\Release` to install it into your local instance.

## Quick Start

1. Choose a [provider](#provider-setup) and obtain an API key if required.
2. Open `Tools > Options > AI Studio > General`. Set **AI Provider** and **Language Model**, then enter the endpoint and key your provider requires.
3. Select a method in the editor, right-click and choose `AI Studio > Refactor`. Inspect the response in Chat.

```text
Refactor → Chat
           ├── Copy                → Copy the suggestion to the clipboard
           └── Replace Selection   → Preview the diff
                                     ├── Apply  → Update the selection
                                     └── Cancel → Keep the original code
```

## Provider Setup

AI Studio supports four providers out of the box. Switch between them at any time under `Tools > Options > AI Studio > General`.

![General settings for the AI provider, endpoint, masked API key, language model and Show Request Preview set to False](docs/images/general-settings.png)

### OpenAI

| Setting | Value |
| --- | --- |
| AI Provider | `OpenAI` |
| API Key | Your key from [platform.openai.com/account/api-keys](https://platform.openai.com/account/api-keys) |
| Language Model | e.g. `gpt-4o-mini`, `gpt-4o`, `o4-mini` |
| API Endpoint | `https://api.openai.com/v1/` (default) |

### Azure AI

Use this provider for Azure AI Foundry or Azure OpenAI resources that expose the Azure `openai/v1` endpoint.

| Setting | Value |
| --- | --- |
| AI Provider | `AzureAI` |
| API Key | Your key from the Azure portal or Azure AI Foundry |
| Language Model | The Azure model or deployment name, e.g. `gpt-4o-mini` |
| API Endpoint | e.g. `https://your-resource.openai.azure.com/openai/v1/` |

> Enter the Azure base URL only. AI Studio appends `/chat/completions` automatically.

### Anthropic (Claude)

| Setting | Value |
| --- | --- |
| AI Provider | `Anthropic` |
| API Key | Your key from [console.anthropic.com/settings/keys](https://console.anthropic.com/settings/keys) |
| Language Model | e.g. `claude-sonnet-4-6`, `claude-opus-4-6`, `claude-haiku-4-5` |
| API Endpoint | *(not used — hardcoded to `https://api.anthropic.com/v1/messages`)* |

### Ollama

[Ollama](https://ollama.com) can run models locally on your machine or via the Ollama cloud.

#### Local

| Setting | Value |
| --- | --- |
| AI Provider | `Ollama` |
| API Key | *(leave empty)* |
| Language Model | e.g. `llama3.2`, `mistral`, `codestral` |
| API Endpoint | `http://localhost:11434` |

Pull a model first with `ollama pull llama3.2`, then start Ollama before using AI Studio commands.

#### Cloud

| Setting | Value |
| --- | --- |
| AI Provider | `Ollama` |
| API Key | Your key from [ollama.com](https://ollama.com) *(if required)* |
| Language Model | e.g. `mistral`, `llama3.2` |
| API Endpoint | `https://ollama.com` |

> AI Studio uses Ollama's native `/api/chat` endpoint. The endpoint field should be the **base URL only** — do not include `/api` or any path suffix.

### Using Any Other OpenAI-Compatible Endpoint

Select `OpenAI` as the provider and change the **API Endpoint** to your private or self-hosted URL (e.g. `https://llm.internal/api/v1`). Enter the API key issued by that gateway and set the appropriate model name.

## Review requests and protect sensitive data

Requests are sent without a review dialog by default. Enable **Show Request Preview** under `Tools > Options > AI Studio > General` to review commands, chat messages and regenerated requests before sending. The dialog shows the provider, model and estimated input size. Inspect **Selection / diff** and **Additional context** when available. **Full request** shows the text for each role, including earlier messages and project preferences. Choose **Cancel** to leave the request unsent. The estimate uses one token per four UTF-8 bytes, rounded up. Actual usage depends on the model and request format.

![Review request showing the estimated input tokens, a masking warning and the selected code](docs/images/request-preview.png)

Even with the preview off, AI Studio replaces detected secrets with `[REDACTED]` before sending. Checks include common API keys, bearer tokens, password assignments, connection strings and private key blocks. An entire assignment line may be masked. Review the result carefully. Detection can miss unusual formats or hide harmless examples. Editor actions are unavailable when the selected source was masked or the proposed code contains a redaction marker.

### Project instructions

For a document with a loaded Roslyn project, place a UTF-8 `.aistudio.md` file next to the project file (16 KiB maximum). For example, add `Use our existing Result<T> type for validation errors.` Enable **Show Request Preview**, then in the command preview select **Include project instructions** and review the full request. Inclusion is off by default. Only include trusted instructions. They become part of that conversation and remain available to follow-ups.

## Chat history and models

Use the toolbar at the top of Chat to switch conversations or models, or export the current chat as Markdown.

![AI Studio Response toolbar with New chat, History, Models and Export](docs/images/chat-toolbar.png)

```text
Chat
├── New chat   Start fresh and keep the previous chat in memory
├── History    Open, delete or clear previous chats
├── Models     Test the connection, choose a model or enter its name
└── Export     Save visible messages as Markdown
```

### Session history

Starting another command or a new chat keeps up to 20 previous conversations in memory, newest first. **History** restores messages, drafts and the original command context, including any source code or Git diff. Opening a conversation sends nothing. A follow-up or regeneration sends the restored context to the **currently configured provider and model**. Review your settings before switching providers.

Switching chats stops the current request. Incomplete command streams are discarded. An interrupted follow-up returns to the input box as a draft. To apply code from a restored conversation, run the command again against the current editor selection.

**Clear history** removes previous chats and keeps the active one open. To remove everything, choose **New chat** first and then clear history. History stays in memory unless you explicitly choose **Export**. Export saves the visible conversation as a Markdown file without hidden command context, system instructions or unsent drafts. Review the file before sharing it. Closing the Visual Studio instance ends the session.

### Connection test and model selection

Configure the provider, endpoint and credentials under `Tools > Options > AI Studio > General`. Open **Models** and check the destination before choosing **Test connection and list models**. The test requests the model catalog without sending a prompt or source code. It uses HTTPS or loopback HTTP and does not follow redirects.

![Language model dropdown showing available OpenAI models](docs/images/model-selection.png)

A successful list request confirms access to the catalog. Individual models may have different permissions or lack chat support. If discovery is unavailable, type a chat model or Azure deployment name manually. **Save model** updates the global Language Model setting for future requests. **Cancel** leaves it unchanged.

## Review context menu responses in Chat

All context menu commands show their responses in the Chat window first. No setting is required, and files stay unchanged until you choose to apply a result. This works with every provider, including local Ollama.

- **Replace Selection** is available for Add Summary, Add Comments, and Refactor.
- **Insert into Editor** is available for Code It and inserts after the original selection.
- **Copy code** above a fenced code block copies just that block.
- **Copy** is available for all responses, including explanations, security reviews, and unit tests.

Editor actions open a diff preview with **Apply** and **Cancel**. They target the original file and selection even after you switch editors. If that selection has changed or its editor has closed, run the command again. Cancelled, failed, or empty responses cannot be applied. Follow-up questions retain the original code and command context. You can ask why a change was proposed even after a code-only command. The initial output rules apply only to the first answer.

Editor actions accept raw code or a single complete fenced block. Mixed or incomplete fences disable the action. For C#, AI Studio also checks the proposed edit in the original document for new syntax errors. Add Comments and Add Summary must preserve C# tokens, directives and inactive code. These checks do not compile the project, prove equivalent behavior or validate other languages. Review the diff before applying.

## Command Cheat Sheet

| Command | When to use | Output |
| --- | --- | --- |
| Code It | Turn TODOs or signatures into working code. | Shows an implementation in Chat with an insert action. |
| Add Comments | Document existing logic without manual XML comments. | Adds inline comments or summaries. |
| Add Summary | Produce XML doc comments for public APIs. | Generates `<summary>` and related tags. |
| Refactor | Improve readability or performance of selected code. | Shows an optimized version in Chat with a replace action. |
| Explain | Understand unfamiliar code quickly. | Displays a plain-language explanation. |
| Security Check | Inspect code and, for loaded C# projects, dependencies and upstream callers. | Shows security findings with evidence, confidence, existing mitigations and suggested fixes. |
| Analyze Performance | Review selected C# code and its solution dependencies for potential runtime bottlenecks. | Shows evidence, confidence, suggested fixes, and analysis coverage in Chat. |
| Add Unit Tests | Generate unit tests tailored to the selected method. | Creates a new test class or method snippet. |
| Generate Commit Message | Draft a Conventional Commit from a Git diff. | Copy the draft from Chat. |
| Generate PR Description | Summarize changes against a base branch. | Title, summary, risks and suggested checks. |
| Review Git Changes | Inspect a repository diff. | Prioritized findings and suggested fixes. |
| Review Selection | Inspect selected code or select the whole file. | Evidence, impact and regression tests. |
| AI Studio: Explain Build Error | Right-click one source diagnostic in Error List. | Causes, alternatives and verification steps. |
| AI Studio: Fix Build Error | Right-click one source diagnostic in Error List. | Preview a replacement at the reported location. |
| New Chat | Start a clean conversation without selecting code. | Opens the AI Studio response window with an empty chat. |

## Feature Walkthrough

### Git drafts and review

Open a saved file in the repository and right-click in the editor. Choose **AI Studio > Review Git Changes** to open **Review Git context**. **Generate Commit Message** and **Generate PR Description** open the same dialog with different defaults. Git must be available on PATH. Choose a scope and click **Load diff**.

![Review Git context with Tracked changes vs HEAD selected, Load diff and Select all files](docs/images/git-context.png)

- **Staged changes** compares the index with HEAD. This is the commit draft default.
- **Tracked changes vs HEAD** includes staged and unstaged changes to tracked files. This is the review default.
- **Branch changes vs merge base** compares the current commit with its common ancestor with the specified base. PR drafts default to `origin/main`. Fetch the base first if needed.

The diff covers the repository, including removed lines. Unsaved buffers and untracked files are excluded. Select individual files or use **Select all files**. The first preview is local and may show raw secrets. Choose **Send to** to submit the selection. With **Show Request Preview** enabled, choose **Review request** to check the masked selection before sending. Local diffs can contain up to 1,048,576 characters. If the diff exceeds 48,000 characters, files start unchecked. Select a nonempty subset within that limit. No Git changes, commits or pull requests are made by these commands.

### Build diagnostics

Select one entry with a source file and line in **View → Error List**. Right-click to explain or fix it. AI Studio opens the location and sends the diagnostic and containing C# method, falling back to the line. Rebuild first if the diagnostic is stale. Inspect the proposed diff before applying and rebuild to verify the fix. The optional **Use C# Project Context** setting also applies to diagnostics and Review Selection.

![Visual Studio Error List context menu with AI Studio: Explain Build Error and AI Studio: Fix Build Error](docs/images/build-diagnostics.png)

### Regenerate

Choose **Regenerate** under the latest response to retry using the captured context and currently configured provider. The previous answer is replaced on success. Cancelling preserves it. Editor actions are checked again against the original snapshot. Start a fresh command to use updated source. Once an edit has been applied its original answer cannot be regenerated.

### Code It

1. Place the caret on an empty method or select a stub.
2. Right-click and choose `AI Studio > Code It`.
3. Review the generated implementation and accept or adjust as needed.

### Add Comments

1. Highlight the code you want documented.
2. Run `AI Studio > Add Comments`.
3. Review the commented code in Chat, then choose **Replace Selection** to preview and apply it.

### Refactor

1. Select a method or block.
2. Choose `AI Studio > Refactor`.
3. Compare the result with the original and apply the pieces you want to keep.

### Add Summary

1. Select a method header or type declaration.
2. Run `AI Studio > Add Summary`.
3. Review the documented code in Chat, then choose **Replace Selection** to preview and apply it.

### Explain

1. Highlight unfamiliar code.
2. Choose `AI Studio > Explain`.
3. Read the explanation in Chat and ask follow-up questions.

### New Chat

1. Right-click in the editor and choose `AI Studio > New Chat`.
2. AI Studio opens the response window with an empty conversation.
3. Type a question in the input bar and press Enter to send.

### Security Check

1. Select code that handles I/O, crypto, or user data.
2. Run `AI Studio > Security Check`.
3. For C# code in a loaded solution, AI Studio collects referenced source dependencies and searches up to two caller levels above the selected declarations. Calls through interface/base contracts are labeled as possible dispatch paths. Related method, partial/containing-type and base-declaration attributes are included with source locations where available.
4. Review scope, prioritized findings, file/line evidence, relevant call paths, existing mitigations, exploitation assumptions and suggested fixes in Chat. Follow-up questions retain the collected context. **Stop** or **Esc** cancels collection or the AI response.

Security Check shares the bounded source collector used by Analyze Performance (five outgoing dependency levels, 80 declarations, 80,000 source-context characters, 6,000 examined references and 30 seconds overall). Caller discovery has a separate budget of 24 symbol queries, up to 24 caller declarations within the shared limit, and up to 10 seconds within the overall deadline. Attributes are bounded separately within the source-context budget. Any exhausted limits are reported in the context supplied to the AI.

This is an AI-assisted static review, not complete taint analysis or a guarantee that the application is secure. Collected guards and attributes must be assessed in context; neither attribute presence nor missing local checks alone establish whether an operation is protected. Middleware, global filters, authorization policies, routing and deployment configuration are not exhaustively collected.

Other languages and files outside a loaded C# project retain selection-only security review, explicitly identified as such. The selected code and any collected dependency/caller source are sent to the configured AI provider. Suggested changes are shown in Chat for review and copying; they are not applied automatically. Additional instructions remain configurable under `Tools > Options > AI Studio > Commands > Security Check`.

### Analyze Performance

1. Open a C# file in a loaded solution and select a method or code block (or place the caret inside a method).
2. Choose `AI Studio > Analyze Performance`.
3. AI Studio follows resolved method, constructor, property, field, and event references in the solution. It also collects possible interface implementations and virtual overrides, distinguishing them from known runtime targets.
4. Review findings in Chat: severity, confidence, file/line evidence, conditions under which the issue matters, suggested code changes, and how to validate them. Follow-up questions retain the collected context. Use **Stop** or **Esc** to cancel collection or the AI response.

This is **static analysis**, not a benchmark. It does not execute your code or produce measured speedups. Suggestions are shown for review and copying; this command does not apply edits automatically.

The analysis uses the current editor snapshot, including unsaved changes, and sends the selected code plus collected dependency source to your configured AI provider. Collection runs in the background and is bounded to five dependency levels, 80 declarations, 80,000 source-context characters, 6,000 examined symbol references, and 30 seconds. Selections larger than 40,000 characters must be narrowed. When limits are reached, partial context and coverage limitations are supplied to the AI. It cannot inspect external service internals or unavailable package source, and reflection, delegates, dynamic dispatch, implicit compiler calls, and dependency-injection configuration may require manual investigation. It does not scan every member of every referenced type.

Customize additional instructions under `Tools > Options > AI Studio > Commands > Analyze Performance`.

### Unit Test Generation

1. Highlight a method to test.
2. Run `AI Studio > Add Unit Tests`.
3. For a loaded C# project, AI Studio searches the current solution snapshot for existing xUnit, NUnit or MSTest tests in that project and projects referencing it. Resolved references to the selected method/type rank above class-name matches and general project examples.
4. AI Studio collects up to three reference test classes, their base-class chains (including partial declarations), constructors, setup/teardown code, fixture contracts, and referenced source helpers/builders. xUnit class fixtures and string-linked collection definitions in the test project are followed. Production dependencies are supplied separately.
5. Review the reference classes, suggested destination and proposed tests in Chat. The generation instructions favor the chosen project's conventions, reuse accessible base-class members and existing factories/mocks, and avoid duplicating setup. Conflicting unit/integration infrastructure is presented as alternatives instead of being combined. Follow-up questions retain the collected context.

The output remains a reviewable code suggestion in Chat: this command does not insert tests, validate generated code or run tests. Framework/base-class choices made by the AI still require review. Test discovery requires resolved framework attributes; unloaded projects, missing references, custom frameworks, assembly-wide setup, global imports and external package implementations may limit the result. Other languages and files outside a loaded C# project keep selection-only generation.

Collection is bounded to 300 searched documents, three reference test classes, 24 source types, four infrastructure dependency levels, 12,000 examined symbol references, 48,000 test-source characters and 15 seconds. Production context has a separate budget of 32 declarations, 32,000 source-context characters and 15 seconds. Partial results and exhausted limits are reported to the AI. **Stop** or **Esc** cancels collection or streaming. Source collection never executes test setup or fixture code.

The selected code, collected production dependencies and test infrastructure source are sent to the configured AI provider. Disable **Use Existing Test Context** to send only the selection and configured instructions.

#### Test Configuration

Configure test generation under `Tools > Options > AI Studio > Unit Test`.

![Unit Test settings for existing test context and preferred testing frameworks](docs/images/unit-test-settings.png)

- **Use Existing Test Context** enables solution-aware reference collection (on by default).
- **Preferred Test Project** optionally restricts discovery to an exact loaded project name, such as `MyApp.UnitTests`. This helps separate unit and integration test infrastructure. A missing or unrelated project is reported rather than silently replaced.
- **Unit Testing Framework**, **Isolation Framework**, **Test/Dummy Data Framework** and **Assertion Framework** are fallback preferences when the selected project's examples do not establish a convention.
- **Customize** supplies explicit instructions, such as target project, naming rules or mocking preferences. These take precedence; conflicts with the existing project should be explained in the response.

## Configuration

```text
Tools → Options → AI Studio
                  ├── General    Provider, connection and formatting
                  ├── Unit Test  Test discovery and frameworks
                  └── Commands   Instructions, languages and project context
```

- **General**
  - Set **AI Provider**, **Language Model**, **API Endpoint** and **API Key** using the [provider settings](#provider-setup).
  - Enable **Format Changed Text** to format edits automatically.
- **Commands**
  - Add instructions per command. The task, source-handling rules and required output format take priority. Within those limits, custom preferences take precedence over project conventions and fallback settings.
  - Set **Response Language**, **Code Comments Language** and **Documentation Language** independently. Leave them empty to follow the request and source conventions.
  - Choose **Explanation Detail**, **Comment Density** and **Refactoring Level**. Defaults are Standard, Standard and Conservative.
  - **Use C# Project Context** is off by default. Enabling it sends additional source, including unsaved edits and related declarations, to your provider for Code It, Refactor and Explain. Other analysis and test commands retain their own collection rules.

  ![Commands settings for prompts, languages, C# project context and response style](docs/images/command-settings.png)

- **Unit Test**
  - Configure existing-test discovery, a preferred test project, fallback frameworks and reusable custom instructions.

### Optional C# project context

For a loaded C# document the extension collects language version, nullable mode, target framework when available, selected EditorConfig settings, namespace, containing types and base lists, and up to 40 using directives. Metadata is capped at 4,000 characters. Dependency collection allows two levels, 16 declarations, 24,000 source characters and eight seconds. Selections over 12,000 characters skip dependency traversal. Other languages and unavailable projects use the selection only. The model receives the editor language even without project context.

## Advanced Customization

- **Custom prompts per command**: Tailor Refactor to focus on clarity or Add Summary to document exceptional behavior using `Tools > Options > AI Studio > Commands`.
- **Bring your own endpoint**: Point the extension at a private/self-hosted LLM gateway or any OpenAI-compatible proxy by entering the base URL and model ID in the General page.
- **Formatting control**: Enable *Format changed text* to run Visual Studio formatting on every AI edit to keep diffs clean.
- **Response behavior**: Review the response in Chat. Code It appends code after the selection. Refactor, Add Comments and Add Summary replace the selection after confirmation.

## Troubleshooting and Feedback

- Verify your API key and quota if requests fail; the Output tool window surfaces errors returned by the provider.
- Ensure Visual Studio can reach your provider endpoint (corporate proxies may need to allowlist it).
- Capture screenshots/logs and [open an issue](https://github.com/ekondur/AI-Studio/issues) for bugs or ideas.
- Contributions are welcome via pull requests; please include before/after screenshots for UI tweaks.

## License

AI Studio is released under the [MIT License](LICENSE). Use it in personal or commercial projects with attribution.
