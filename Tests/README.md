# Source analysis regression checks

Run with the .NET 8 SDK or later:

```powershell
dotnet run --project Tests/SourceContextCollector.Tests.csproj
```

The executable uses Roslyn `AdhocWorkspace` fixtures and the production collector source. It checks cross-project and transitive resolution, overload disambiguation, recursion, interface/virtual dispatch, selected interface declarations, constructors and initializers, implicit base construction, fields/properties, extension/local/partial methods, unsaved snapshots, source locations, multi-member selections, unavailable source, context limits, timeout and user cancellation. It does not call an AI provider or execute fixture code.

Security-specific fixtures also verify cross-project upstream callers and validation helpers, caller overload isolation, interface/base-contract call sites, partial/containing/base type attributes and their source locations, reverse-call cycles, caller depth/count limits, annotation bounds, and that performance analysis does not collect callers.

Test-generation fixtures verify semantic test ranking and overload isolation, exclusion of unrelated projects and same-name types, cross-project generic base classes and partial setup, helper/builder dependencies, xUnit class and collection fixtures, NUnit/MSTest detection, preferred-project filtering, inherited tests and colocated helpers, unsaved snapshots, no-match fallback, collection bounds, timeout and cancellation. They inspect collected source evidence, not AI output, and never execute fixture code.

The same executable checks all command prompts, role ordering in follow-up and new chats, language and style preferences, Markdown handling, C# editor safeguards, and optional project evidence. These checks inspect messages and syntax trees without sending requests to a provider.

The Git checks require Git on PATH and create an isolated temporary repository. They cover staged, tracked and branch diffs, size limits, invalid refs and empty results. Replay tests check the original command format and exclude the answer being replaced from follow-up requests.

Chat tests cover bounded history, context copies, interrupted drafts and deletion. A fake HTTP handler checks discovery for all four providers without accessing a live account.

## Request privacy and export checks

The test executable checks Git patch boundaries, local size limits, masking, estimates, instruction files and Markdown export.

- With fresh settings, verify **Show Request Preview** is off. Run a command, send a chat and regenerate. Verify no review dialog appears. Check masking with a synthetic value and a local provider. The Git file picker should still show **Send to**.
- Enable **Show Request Preview** in General and repeat. Verify the dialog appears for all three paths and Cancel sends nothing.
- Load two Git changes. Deselect one, verify the preview excludes its contents, then deselect both and verify review is disabled.
- Use a synthetic password assignment in a selection and verify the full request hides the value. Cancel and verify no provider request was sent. Send the masked selection and verify editor replacement is disabled.
- Put a short preference in .aistudio.md beside the project. Check and uncheck inclusion, verifying the full request and estimate change.
- Cancel a follow-up and verify the draft remains. Copy one fenced block, then export the chat. Verify the file excludes the draft and hidden instructions.

## Productivity smoke checks in Visual Studio

- Start a Refactor request, wait for the response and type a draft. Choose New chat and open the original in History. Verify that the draft returns without an editor apply action. Switch while a follow-up streams and check for stray responses.
- Delete an entry, then clear the previous chats. Check that the current conversation remains. Restart the experimental instance and verify History is empty.
- With a local Ollama server, open Models and list models. Cancel a selection and verify the old setting. Save a different model and verify General reflects it. Stop the server and check the error and manual entry paths.

- Stage a change and edit the same file again. Compare the commit and review previews. Change the base branch and verify the send button stays disabled until the diff reloads. Cancel without sending.
- Build a C# project with an unknown symbol. Right-click its Error List row, explain it, then try Fix Build Error. Verify the correct document and method open. Cancel the diff and confirm no changes.
- Regenerate the initial edit and a follow-up. Check the edit target, cancel during streaming and start a new chat mid-request. No stale reply should appear.

## Prompt smoke checks in Visual Studio

- Set the response language to Turkish and documentation language to English. Run Add Summary on a C# method. Review the XML documentation and ask why the tags were chosen. Expect Turkish prose in the follow-up.
- Verify Code It previews an insertion and Refactor previews a replacement. With a controlled provider, return mixed prose and a fenced block, then a C# comment edit that changes a literal. Neither should offer an editor action.
- With a local provider, compare Explain with **Use C# Project Context** disabled and enabled on a method calling an unsaved helper. Check that only the enabled request includes the helper. Start New Chat and verify that the previous context is absent.

## Visual Studio integration smoke test

Use Visual Studio 2022 17.10+ with the built VSIX in an experimental instance:

1. Open a C# solution with a project reference. Leave changes unsaved in both the selected method and a dependency.
2. Select the calling method and choose **AI Studio > Analyze Performance**. Confirm a response appears in Chat with dependency evidence, original file/line locations and scope limitations.
3. Ask a follow-up about a dependency. Confirm the original analysis context is retained.
4. Start another analysis and use **Stop** during collection, then during streaming. Confirm no cancelled result can be applied and another request can start normally.
5. Start **New Chat** while collection is in progress. Confirm the old request cannot overwrite the new conversation.
6. Try a non-C# file and a C# file outside a loaded project. Confirm a clear unsupported-document message appears without sending an AI request.
7. Run **Security Check** on a service called by a controller with a validation helper and class/method attributes. Confirm the response includes the caller/guard context and qualifies possible dispatch and missing policy/configuration evidence. Ask a follow-up about an upstream guard.
8. For a linked C# file, switch its active project context and confirm dependency resolution follows that project's symbols.
9. Run **Security Check** on a non-C# file and a C# file outside a loaded project. Confirm selection-only review still works and its limited scope is stated. **Analyze Performance** should still require a loaded C# project.
10. Cancel **Security Check** during caller collection, restart it, and open **New Chat** during collection. Confirm cancellation and conversation isolation work. Confirm **Explain** and existing editor diff actions still work.
11. In a solution with a production project, test project and shared test-support project, run **Add Unit Tests** on a method already covered by a test deriving from a base class. Include constructor/setup logic, a fixture, a factory and a builder in the fixture solution. Confirm the response identifies the reference files and proposes reuse of accessible infrastructure without duplicating setup or claiming tests ran. Ask a follow-up about the base class.
12. Add both unit and integration tests for that subject. Confirm the response distinguishes their setup and asks for a choice where necessary. Set **Unit Test > Preferred Test Project** to the unit-test project and rerun; only that project's test classes should be reference candidates. Try a nonexistent project name and confirm the missing-context explanation.
13. Leave changes unsaved in a test base class and rerun test generation. Confirm the fresh setup reaches the response. Cancel during discovery, then start **New Chat** during collection and confirm the old request cannot overwrite the new chat.
14. Disable **Use Existing Test Context**, then test a non-C# file and a C# file outside the solution. Confirm selection-only generation works with fallback framework preferences. Repeated requests should not accumulate old framework instructions.

These UI/provider checks require a running Visual Studio instance and a configured provider; the executable tests do not cover them.
