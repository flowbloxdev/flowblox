# Voice assistants: verification and deployment

Local verification snapshot: December 9, 2026.
Subsequent manual AWS or Alexa console setup does not by itself establish a successful end-to-end voice test.

## Successful checks

| Area | Result |
| --- | --- |
| PHP syntax | All PHP source and test files passed syntax checking |
| PHP/MySQL behavior | 37 checks passed in an isolated, randomly named database |
| .NET client and Alexa | 49 tests passed, including Release configuration |
| WebServer voice services | 8 tests passed, including the launch phase |
| Missing runtime prerequisite | Existing runner test for a missing tool passed |
| Existing input profiles | 9 regression tests passed |
| Real desktop execution views | 42 checks passed in `--execution-views-only` mode |
| WebServer HTTP smoke | Pairing page returned HTTP 200; the separate API port did not expose a public dashboard or unauthenticated commands |
| Apache/PHP | Local health check returned HTTP 200 at `127.0.0.1:8080` |
| Packages | PHP excludes private `config.php`; Lambda includes runtime configuration and four localized Alexa resource assemblies |

The .NET/PHP HTTP tests start temporary PHP servers and a separate test database.
They cover pairing, comparison codes, local confirmation, signed messages, polling,
reply correlation, idempotent retries, incorrect signing keys and installation token revocation.
No existing user projects or external devices were executed.

## Two-second launch phase

Four tests run saved synthetic projects through the real `FlowBloxProjectRunner`:

- Missing required input: no startup acknowledgement.
- `ValidationFlowBlock` with a custom failure message: no startup acknowledgement; the runner response retains the message.
- Four-second delay: acknowledge after two seconds while the flow is still running.
- Immediate success: acknowledge without unnecessary waiting.

The monitor reads real response files through `ProjectExecutions`.
The running test process is a controlled stand-in for process identity checks; no user process is terminated.
These tests cover the runner and monitor, not speech transmission to a real Echo.

The English acknowledgement is "Started. Details are in the web app."
Later results remain in the web app.
The launch phase cannot guarantee error-free future execution; a prerequisite reached later can still fail.

## Additional asynchronous behavior checks

Verified:

- A restart skips 105 stale requests and accepts only a fresh request.
- A request still waiting at the Alexa timeout is atomically discarded and cannot start after reconnect.
- Repeating the expired request ID does not create another run.
- Expiry does not falsely describe an already claimed execution as safely cancelled.
- Empty input dictionaries remain JSON objects in the PHP/.NET round trip.
- Default questions and complete spoken commands retain the distinction between on and off.

No external two-minute flow or real Echo was started by these checks.
The local database matches the final `001_initial.sql` baseline.
Public hosting and Amazon speech recognition require separate verification.
The entire voice integration uses guided fire-and-forget without workflow-result retrieval.

## Separate failing test

The `--launcher-only` mode completed 21 checks, then failed in the unchanged
`FlowBlox.Avalonia/ViewModels/ProjectShortcutSection.cs` at line 53:
`ArgumentOutOfRangeException` from `ObservableCollection.MoveItem` in the `Items` setter.

This failure is in launcher list synchronization, which was not changed for voice integration.
The launcher test was not counted as successful.
The separate execution-view test passed completely.
The new toolbar button was visually checked in the generated desktop screenshot.

## Local artifacts

- PHP project: `C:\Projekte\other\flowblox-skill-api`
- PHP upload: `flowblox-skill-api/artifacts/flowblox-skill-api.zip`
- Lambda Release package: `flowblox/artifacts/voice/flowblox-alexa-lambda.zip`
- Skill manifest, six interaction models and icons: `flowblox/artifacts/voice/flowblox-alexa-skill-package.zip`
- Lambda deployment template and instructions: `FlowBlox.Alexa/template.yaml` and `README.md`
- Repeatable checks: `scripts/Test-SpeechIntegration.ps1`
- Packaging without automatic compilation: `scripts/Package-AlexaSkill.ps1`

The agent generated these packages locally.
The source manifest contains explicit placeholders for the Lambda ARN and privacy policy URL.
The fbx app icons are included; complete certification details before public submission.
Manual upload and configuration are separate from the local verification results.

## Operating environment and remaining setup

XAMPP Apache was configured on `127.0.0.1:8080` with the dedicated `flowblox_skill_api` MySQL database.
The API source is alongside the other repositories because Windows permissions prevented creating `C:\inetpub\htdocs`.
An Apache alias maps `/skill-api` to the public `api/` directory.
Local SSL is disabled for this loopback development setup; public hosting must use HTTPS.

During the initial smoke test, another WebSocketService occupied ports 9001 and 9002.
That service was not stopped or modified.
The smoke test used free ports in an isolated `global_configuration.xml`.
If that conflict still exists, choose available ports in the WebServer configuration or resolve it administratively.

Before a complete Alexa voice test:

1. Deploy PHP to public HTTPS hosting and create its private configuration.
2. Configure the matching signing secret privately in the .NET Lambda.
3. Register the skill, deploy the Lambda and restrict its Alexa trigger to the exact skill ID.
4. Import and build the language models, enable Development testing and complete locally confirmed pairing.
5. Exercise project commands mapped to saved profiles.
6. Apply for certification and public release only when ready.

Actual Alexa speech recognition and Amazon certification were not verified by local tests.
Native Smart Home device models and routine Custom Tasks are not implemented in this initial scope.

## Five languages and layer ownership

- All 37 generated speech texts live exclusively in `FlowBlox.Alexa/Resources/AlexaTexts*.resx`.
- English is the neutral default; German, French, Japanese and Spanish have localized resources.
- Interaction models cover `en-US`, `en-GB`, `de-DE`, `fr-FR`, `ja-JP` and `es-ES`.
- Integration replies contain `MessageCode` and `MessageArguments`, without project output.
- Custom project commands and questions are not translated.
- The PHP/.NET round trip verifies the request locale and neutral message code.
- Handler tests cover the five languages, English fallback and unchanged custom questions.
- Missing or unsupported request languages fall back to English.
- The existing app icon was exported at 108 and 512 pixels and included in the manifest and package.
- `scripts/Prepare-AlexaLiveTest.ps1` creates a separate configured manifest without publishing.

See [Alexa live test setup](alexa-live-test.md) for deployment and acceptance steps.

An additional isolated Apache test verified direct shared-hosting upload.
On a free loopback port, Apache loaded the root `.htaccess` with `mod_rewrite`.
`index.php?route=health` returned HTTP 200.
Six private paths covering schema, configuration, source, documentation, Git metadata and an artifact returned HTTP 403.
The existing XAMPP service was not reconfigured for this test.

## Reduction to guided fire-and-forget

The result endpoint, dataset DTOs, speech formatter, worker result projection,
ten unused speech texts per language and the dedicated database reference/index were removed.
Obsolete migrations were removed after comparing the local database's columns, indexes and foreign keys
with a fresh database created from `001_initial.sql`. Application data was preserved.
The `ExecutionId` in an individual startup acknowledgement remains solely for correlation.

The fast-success test contains synthetic project output and verifies that it does not enter the integration reply.
The HTTP test expects `invalid_operation` for the removed result operation.
Existing launch-phase failure and long-running-flow tests remain active.
The web app retains its existing execution history and project output.

## Unique answer slots

The answer slots are `TextAnswer`, `NumberAnswer` and `BooleanAnswer`.
Language models, dialog models and Lambda elicitation use the same unique names.
Six model contract tests verify consistent slot types across all locales.
Handler tests cover elicitation and consumption of all three answer types.

After this correction, replace the complete interaction model, rebuild it and upload the updated Lambda ZIP.
A successful model build in Amazon's Developer Console is a separate check from the local tests.