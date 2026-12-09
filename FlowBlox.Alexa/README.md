# FlowBlox Alexa Skill (.NET 10)

This is the Alexa skill backend, deployed as an AWS Lambda function.
The PHP queue API is a separate deployment.
Alexa.NET 1.22 is a community SDK, not an official Amazon ASK SDK.
Amazon supports C# Lambda skill backends.

## What users install

Users enable the registered skill in Alexa. No executable is installed on an Echo.
The developer deploys the Lambda binaries, imports the supported interaction models and registers the Lambda ARN in Alexa.

## Before the first real Alexa test

1. Deploy the PHP Skill API at a publicly reachable HTTPS `/skill-api/` endpoint.
   Apply `schema/001_initial.sql` to a new dedicated MySQL database.
2. Create a Custom Skill with primary locale `en-US`, then add `en-GB`, `de-DE`, `fr-FR`, `ja-JP` and `es-ES`.
   Use invocation name "flow blox", except Japanese, which uses "フローブロックス".
   Final naming and trademark requirements remain subject to Amazon review.
3. Deploy the .NET 10 Lambda, for example in `eu-west-1`, with 512 MB memory and an eight-second timeout.
   Set these environment variables privately:

   | Variable | Value |
   | --- | --- |
   | `FLOWBLOX_SKILL_API_URL` | `https://www.flowblox.net/skill-api/` |
   | `FLOWBLOX_SKILL_SERVICE_SECRET` | The same private `service_secret` used by PHP |
   | `FLOWBLOX_ALEXA_SKILL_ID` | The exact `amzn1.ask.skill...` identity |

4. Restrict the Alexa Skills Kit trigger to that exact skill ID.
   Do not enable a public Function URL. `template.yaml` declares the corresponding `EventSourceToken` restriction.
5. Import each matching JSON file from `skill-package/interactionModels/custom/` and build each language model.
   Set the skill endpoint to the Lambda ARN.
6. Replace placeholders in `skill-package/skill.json` before importing the manifest.
   The fbx app icons are included. Public submission also requires a real privacy policy and certification details.
7. Enable testing under Test > Development in the Developer Console.
   The simulator and Echo devices associated with the developer account can test before public certification.

The handler is `FlowBlox.Alexa::FlowBlox.Alexa.Function::FunctionHandler`.

For step-by-step instructions, see [Alexa live test setup](../docs/alexa-live-test.md).
The public PHP URL is required from AWS even for development-mode tests.
The agent prepared local artifacts; deployment to AWS and the developer account is a separate setup step.

## Pairing

Start the local flowblox WebServer. Tools > Connect a voice assistant opens `/integrations`.
Select the PHP endpoint and request an eight-digit code.
Say "Alexa, open flow blox", followed by "Connect with code" and your code.
Compare Alexa's six-digit response with the web app and confirm locally.
"Check the connection" reports whether confirmation is complete.

## Commands and questions

Configure project-scoped commands and field questions in the web app.
Map a command to a saved profile, for example:

- Command name: "alarm on"; alias: "the alarm on".
- User request: "Run alarm on".
- Missing required input: ask the custom question or localized default and collect the answer with `Dialog.ElicitSlot`.
- Optional inputs never trigger questions.
- Profile values remain fixed unless a field explicitly permits assistant input.
- Secret fields cannot be collected by voice.
- Execution confirmation is separate from collecting missing input.

The answer slots have unique names: `TextAnswer`, `NumberAnswer` and `BooleanAnswer`.
Language models, dialog models and the Lambda handler use the same names.

"Cancel" ends the voice interaction; an already started flow continues.
After a transport timeout, inspect execution history before repeating a command.
The skill does not claim that queued or started flow effects were rolled back.

## Guided fire-and-forget

A request waits for the launch phase, not flow completion.
The launch phase observes the runner for up to two seconds.
An early runtime failure, prerequisite error or validation abort prevents a successful acknowledgement.
A successful early completion is acknowledged immediately.
A runner demonstrably still active after two seconds is acknowledged as started.
An unverifiable start is reported as uncertain.

The default English reply is "Started. Details are in the web app."
The request then ends; progress and results remain in the web app.
Even a quickly completed flow returns only the startup acknowledgement.
There is no workflow-result retrieval API, dataset speech output or automatic delayed completion announcement.
Later errors are visible in the web app; launch observation cannot guarantee error-free future execution.

The general job lifetime is 30 seconds. Alexa jobs use six-second expiry and five-second relay waiting.
The local start deadline reserves two seconds for observation and one second for the reply.
No new execution starts after that deadline.
Undelivered requests are atomically discarded when the relay times out.
Claimed requests are never described as safely cancelled and are not redelivered.
Every poll discards stale waiting requests; expired IDs remain idempotency tombstones.

Alexa supports multi-turn conversations. Its approximately eight-second deadline applies to each response.
Required questions keep the dialog open; startup acknowledgement ends it.
Progressive responses do not extend the deadline.
Proactive Events require consent and a predefined event schema; arbitrary delayed workflow announcements are not promised.

## Languages

All generated wording is owned by `Resources/AlexaTexts*.resx` in this project.
English is the default, with German, French, Japanese and Spanish translations.
The integration library and worker return neutral message codes and arguments.
Custom questions and project commands are not translated.

The English default required-input prompt is "What is the value for input parameter XY?"
Leaving a custom question empty selects the default in the assistant's language.
Only missing required inputs are requested.

## Testing

`FlowBlox.Integrations.Tests` covers the SDK handler, identity/freshness checks,
typed slot elicitation, model contracts and shared client.
With `FLOWBLOX_SKILL_API_SOURCE` and `FLOWBLOX_TEST_PHP` set, HTTP round trips use temporary PHP processes
and randomly named MySQL schemas. Fixtures never read production configuration.

Actual speech recognition, invocation naming and public certification require external verification.
Native Smart Home interfaces and routine Custom Tasks are separate future integrations.
The custom skill does not promise dynamically populated project/profile dropdowns in Alexa's routine editor.

## Prepared packages and database baseline

- `artifacts/voice/flowblox-alexa-lambda.zip`: tested Release DLLs, dependencies and runtime configuration.
- `artifacts/voice/flowblox-alexa-skill-package.zip`: manifest template, six interaction models and fbx icons.
- `scripts/Package-AlexaSkill.ps1`: packages existing tested outputs without compiling or deploying.
- `scripts/Prepare-AlexaLiveTest.ps1`: creates a separate configured manifest copy without publishing.

See [Verification and deployment](../docs/voice-assistants-validation.md) for results and remaining setup.
For an alternative packaging route, with Amazon.Lambda.Tools installed:

    dotnet lambda package --project-location FlowBlox.Alexa --configuration Release --output-package artifacts/flowblox-alexa.zip

The SAM template deploys the existing prepared ZIP.
For a new PHP database, apply only `schema/001_initial.sql`.
The local database matches that baseline; obsolete migrations were removed without deleting projects or bindings.