# Voice assistants: architecture and implementation plan

Date: December 9, 2026. Agreed architecture: one local installation per Alexa binding.

## Components

- `FlowBlox.WebServer` (.NET): dashboard on port 9001, authenticated command API on port 9002 and a hosted `BackgroundService`.
  The worker polls the PHP Skill API through outbound requests. No additional Windows service or router port forwarding is required.
- `flowblox-skill-api` (PHP/MySQL): a separate project alongside `flowblox-api`, with a dedicated `flowblox_skill_api` database.
  Handles installation tokens, account-free pairing, queueing, correlation and replies. PHP hosting does not need a .NET process.
- `FlowBlox.Alexa` (.NET/AWS Lambda): Alexa.NET models, skill handler, localized interaction models and skill manifest.
  Deploy the Lambda to AWS, register the skill with Amazon and enable it through Alexa.
  No .NET executable is installed on the Echo. Restrict the Lambda trigger to the exact skill ID.
- The existing `flowblox-api` is an architectural reference for DTO conventions, request IDs, error codes,
  private configuration, isolated database storage and synthetic tests. Project Space accounts are not required.

## Profiles as commands

Voice metadata is separate from `ProjectInputConfiguration` profiles.
`ProjectSpeechConfigurations` stores commands per `ProjectGuid`, including enablement, aliases,
optional execution confirmation and `ProfileId`, plus questions and input permissions per `FieldName`.
The scopes are global connection/pairing, project configuration and command-to-profile assignment.

Existing profile values and project defaults are reused. The read-only local developer profile is excluded.
Fixed profile values cannot be overridden through voice; only explicitly permitted parameters may be changed.
Password fields cannot be collected by voice. Missing optional fields never trigger a question.
Valid `false` and `0` values satisfy required inputs. Selection fields are checked against their allowed values.

Metadata is stored in `speech/projects.json` under the flowblox user data directory, keyed by project GUID.
It belongs to the local installation and does not automatically travel with a copied project file.

## Message flow

Alexa -> .NET Lambda -> PHP Skill API -> queue -> local .NET polling worker -> shared execution service.

Replies use the same job ID. Each request prepares the profile, asks for a missing required parameter,
requests execution confirmation or starts the existing runner.
Long-running flows execute outside the HTTP request.

The general job lifetime is at most 30 seconds. Alexa needs a complete response within approximately eight seconds.
The Lambda uses a shorter six-second deadline. Alexa jobs expire after six seconds; the relay waits five seconds.
A timeout does not establish that an already started flow stopped.

Expired requests never start later. Claimed execution jobs are not delivered again automatically.
The same request ID and content identify the same job; different content with the same ID is rejected.
Pending dialogs are bound to the pairing generation, profile and configuration fingerprint.
Changes require preparing the command again.

## Security and pairing

1. With the WebServer running, Tools > Connect a voice assistant opens its integration page.
2. The installation registers with a cryptographic token protected locally for the current Windows user.
3. Request a short-lived, single-use code and provide it to the skill.
4. Alexa returns a comparison code. The local app shows the incoming request and the same code.
   Only explicit local confirmation activates the binding to the Alexa identity authenticated by the skill.
5. Each Alexa binding points to one installation. Revocation removes bindings and blocks pending jobs.

All public connections use TLS. HTTP is allowed only for explicit loopback development.
The Lambda authenticates to PHP with HMAC-SHA256 over a timestamp, nonce and exact request body.
Nonces are single-use and the timestamp window is bounded.
The Lambda checks the skill ID and accepts invocations through an Alexa Skills Kit trigger restricted to that ID.
There is no public debug bypass.

PHP does not trust arbitrary user or installation IDs without the matching authentication.
Tokens, codes and input values are not written to technical logs; request IDs may be logged.
Pairing codes expire, are rate-limited and are single-use. Installation tokens are stored only as hashes.

The relay is a trust boundary and can see transmitted dialog data; this is not end-to-end encryption.
Local web configuration requires password protection or loopback access.
Bindings and profile permissions can be revoked.

## Local operation

XAMPP is installed under `C:\xampp`; API source is under `C:\Projekte\other\flowblox-skill-api`.
The available Windows permissions did not allow creating `C:\inetpub\htdocs`.

Apache maps only `api/` to `/skill-api` and listens on `127.0.0.1:8080`.
Windows blocked port 80 during setup. Local SSL listeners are disabled; production requires HTTPS.
Private configuration and database scripts are protected from public access.
A separate database and restricted user prevent access to Project Space data.
Production credentials are excluded from source control and release packages.

Short long-polling requests with backoff avoid WebSocket requirements on PHP hosting.
The local worker can start offline; dashboard and relay connection states are displayed separately.

Alexa connection controls are hidden until `index.php?route=health` returns an HTTP success response.
Set the endpoint through `Api.SkillServiceBaseUrl` in FlowBlox options, then restart the WebServer.
The option is initially populated with `https://www.flowblox.net/skill-api/`; missing, blank or invalid values
are configuration errors, with no runtime fallback. The connection page displays this centrally configured endpoint.
Existing installation credentials remain bound to their registered endpoint; disconnect before changing the option.
No `UP`/`DOWN` response body is required. Network failures, timeouts and HTTP errors leave the feature unavailable
without an error dialog or startup failure. The desktop rechecks before opening the connection page.
Health requests have a three-second timeout and their result is cached for 30 seconds; user actions request a fresh check.
The worker waits without polling while no installation is configured and skips job polling while the API is unavailable.

## Implementation plan

1. Document the architecture and contract; inspect existing PHP API and .NET client conventions.
2. Implement PHP schema, authentication, pairing, revocation, queueing, atomic delivery and replies.
3. Run isolated PHP/MySQL tests for ownership isolation, expiry, replay, duplicate requests and correlation.
4. Implement shared .NET DTOs, the Skill API client, profile metadata and local execution preparation.
5. Integrate the hosted worker, command API, web configuration and desktop Tools entry.
6. Implement the .NET Alexa Lambda, localized dialog models and targeted tests.
7. Configure local XAMPP and the database; verify the HTTP and polling flow.
8. Document verification results and deployment artifacts before uploading.
9. Verify real Alexa interaction after public HTTPS PHP deployment, Lambda setup and skill registration.

## Verification scope

Synthetic profiles; required versus optional fields; `false` and `0`; prohibited overrides; profile changes;
dialog ownership; unconfirmed pairing; invalid or expired codes; replay; token revocation; foreign jobs;
duplicate execution; 30-second general lifetime and shorter Alexa budget; offline installation and reconnect;
PHP failures without leaking secrets.

Do not run an automatic full solution build. Record the results of targeted checks.
See [Verification and deployment](voice-assistants-validation.md).

## Field synchronization and UI

- Tools > Connect a voice assistant is available while the WebServer runs and opens its local pairing page.
- The execution window's voice configuration toolbar button opens the same project configuration as the web app.
- Project > Voice configuration lists current input fields, optional custom questions, input permissions and answer types,
  followed by command-to-profile assignments. Names, aliases and optional execution confirmation belong to each command.
- `FieldName` is the key. Newly discovered fields appear without being enabled automatically.
  Removed fields cannot be executed; their metadata is retained with a recovery notice.
  Without a stable field ID, a rename is treated as a removed field plus a new field.
- Dialogs fingerprint current fields, profile values and voice configuration; changes require restarting the dialog.
  Saving in the web app detects concurrent edits and does not overwrite newer configuration.
- The selected catalog entry is stored so normal voice requests do not need to load every project.

## Implementation status and handoff

The implementation includes the PHP API and schema, HMAC and replay protection, account-free pairing with local confirmation,
token revocation, a hosted .NET polling worker, separate command API port, project voice configuration,
desktop and web entry points, the .NET Alexa Lambda, localized models and a deployment template.

Local health check: http://127.0.0.1:8080/skill-api/index.php?route=health

The local `flowblox_skill_api` database and restricted runtime user are configured.
Private settings remain in `flowblox-skill-api/config/config.php` and are excluded from upload packages.
Installation tokens are hashed server-side and protected for the local Windows user.
The local API on port 9002 uses a separate token.
Lambda HMAC credentials are never distributed to desktop clients.

Disconnecting deletes the installation server-side and invalidates its old token.
Request and reply contents are cleaned up after one hour; idempotency metadata remains for up to one day.
The pairing generation is part of the local dialog owner, invalidating old dialogs after re-pairing.

Repeatable checks: `scripts/Test-SpeechIntegration.ps1`.
Public HTTPS deployment, Lambda configuration, skill registration, language model import, real speech recognition
and any certification remain external verification steps.
Native Smart Home interfaces, routine Custom Tasks and mDNS are outside this first implementation.

## Asynchronous execution and launch phase

An integration request waits for startup confirmation, not flow completion.
The default English acknowledgement is: "Started. Details are in the web app."
This completes the Alexa request; the running flow does not acquire a 30-second runtime limit.

When the relay stops waiting, an undelivered job is atomically discarded (`request_expired`).
For an already claimed job, it does not claim successful cancellation (`response_timeout`).
Every poll invalidates expired waiting jobs, including after a restart.
Expired request IDs remain as tombstones and cannot create another run when retried.

The launch phase observes the runner for up to two seconds:

- Early runtime failure, failed prerequisite or validation abort: no success acknowledgement.
- Successful completion before the observation period ends: acknowledge immediately.
- Runner demonstrably still active after two seconds: acknowledge startup.
- Startup cannot be verified: report that uncertainty.
- Later errors and results remain in the web app. The launch phase cannot guarantee error-free future execution.

Before starting, the request budget must leave two seconds for observation and one second for the reply.
Once that start deadline passes, no new run is started. The flow itself may continue for longer.

The entire voice integration uses guided fire-and-forget.
There is no result intent, result retrieval API, dataset speech output or automatic later completion announcement.
Even a flow that finishes successfully during the launch phase returns only the startup acknowledgement.

Full German command sentences can match the extracted command without losing on/off distinctions.
Ambiguous assignments remain errors. The English default question is "What is the value for input parameter XY?"
A configured custom question overrides the default; optional values are never requested.
The web editor indicates that an empty custom question uses the assistant's localized default.

Alexa supports multi-turn dialogs; its response deadline applies to each turn, not the whole conversation.
Required-input questions keep the dialog open; the selected startup flow ends it after acknowledgement.
Proactive Events require permission and a predefined Amazon event schema, so arbitrary delayed completion speech is not promised.

## Language ownership and baseline schema

All 37 generated speech texts live exclusively in `FlowBlox.Alexa/Resources/AlexaTexts*.resx`.
The integration library and worker return neutral status/message codes and arguments.
Custom questions remain user-defined text; project commands are not localized.
The request locale is forwarded for interpreting inputs and generating adapter-specific replies.

English is the default, with German, French, Japanese and Spanish translations.
Alexa models are supplied for `en-US`, `en-GB`, `de-DE`, `fr-FR`, `ja-JP` and `es-ES`.
Setup instructions and acceptance checks: [Alexa live test](alexa-live-test.md).

For a new PHP database, apply only `schema/001_initial.sql`.
The existing local database matches that baseline; obsolete migrations have been removed.
Existing project and pairing data were preserved.

## References

- https://developer.amazon.com/en-US/docs/alexa/build/build-your-skill-overview.html
- https://developer.amazon.com/en-US/docs/alexa/custom-skills/send-the-user-a-progressive-response.html
- https://developer.amazon.com/en-US/docs/alexa/custom-skills/host-a-custom-skill-as-a-web-service.html
- https://github.com/timheuer/alexa-skills-dotnet
- https://www.rfc-editor.org/rfc/rfc8628.html (security principles; no claim to implement the OAuth Device Grant)
- https://github.com/flowbloxdev/flowblox-api