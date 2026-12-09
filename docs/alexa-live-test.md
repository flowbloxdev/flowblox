# Alexa live test setup

The local packages are prepared. Configure public PHP hosting, AWS Lambda and the registered skill before the full voice test.
Development testing does not require public Skill Store release or certification.

All generated speech texts belong to the Alexa project; English is the default.
The integration returns neutral message codes and arguments, without project output or generated speech.
Custom project commands and questions remain unchanged.

## Prepared files

| File | Purpose |
| --- | --- |
| `C:\Projekte\other\flowblox-skill-api\artifacts\flowblox-skill-api.zip` | PHP upload without private configuration |
| `artifacts/voice/flowblox-alexa-lambda.zip` | Tested C# Lambda code and localized resources |
| `artifacts/voice/flowblox-alexa-skill-package.zip` | Manifest template, six interaction models and fbx icons |
| `FlowBlox.Alexa/template.yaml` | Optional SAM deployment of the existing Lambda package |
| `scripts/Prepare-AlexaLiveTest.ps1` | Separate manifest copy with the Lambda ARN and privacy policy URL |

The source manifest contains placeholders for deployment-specific values.
The Lambda package is backend code, not an executable installed on an Echo.
Users enable the registered skill.
The included icons reuse the existing app artwork at 108 and 512 pixels with transparent padding.

## 1. Configure public PHP hosting

1. Extract and upload the PHP package. Prefer exposing only `api/` as `/skill-api/`.
   Keep `src/`, `config/`, `schema/` and `scripts/` protected or outside the web root.
   Without an alias, upload the entire package including `.htaccess` directly to `/skill-api/`.
   Its rules expose only the API entry point and deny private files.
   This option requires Apache 2.4, `mod_rewrite` and enabled `.htaccess` overrides.
2. Create a dedicated MySQL database and restricted runtime user.
   Apply only `schema/001_initial.sql` to a new database using an administrative connection.
   The local database already matches this baseline; no additional migration scripts are required.
3. Create a private `config/config.php` from `config/config.example.php` using the hosting credentials.
   Alternatively, point `FLOWBLOX_SKILL_CONFIG` to a private file outside the web root.
4. Generate a cryptographically random `service_secret` with at least 32 bytes of entropy.
   Set exactly the same secret text privately in the Lambda.
   Never distribute it to desktop clients. Keep `allow_loopback_http=false`.
5. Confirm that https://www.flowblox.net/skill-api/index.php?route=health returns JSON with HTTP 200.
   Forward Authorization headers to PHP.
   At least two concurrent PHP requests must be possible: Alexa waits for the local poller's reply.
   For direct uploads, `/skill-api/schema/001_initial.sql` and `/skill-api/config/config.example.php`
   must return HTTP 403 or 404.
6. Run the CLI script `scripts/cleanup.php` every five minutes through cron.

The local XAMPP settings and credentials are not hosting settings and are excluded from the upload.
See `docs/deployment.md` in the PHP project for details.

## 2. Register the skill and deploy Lambda

1. In the Alexa Developer Console, create a Custom Skill with your own backend.
   Choose English (US), `en-US`, as the primary locale and note its generated skill ID.
2. Create a Lambda in a region supported by Alexa, for example `eu-west-1` for the initial European test.
   Select .NET 10, x86_64, 512 MB memory and an eight-second timeout.
   Upload `flowblox-alexa-lambda.zip` as its code.
3. Set the handler to `FlowBlox.Alexa::FlowBlox.Alexa.Function::FunctionHandler`.
4. Set these environment variables privately:

   | Variable | Value |
   | --- | --- |
   | `FLOWBLOX_SKILL_API_URL` | `https://www.flowblox.net/skill-api/` |
   | `FLOWBLOX_SKILL_SERVICE_SECRET` | The same private signing secret as PHP |
   | `FLOWBLOX_ALEXA_SKILL_ID` | The exact ID of the registered skill |

5. Add an Alexa Skills Kit trigger and enable skill ID verification for that exact ID.
   A basic execution role for CloudWatch logs is sufficient.
   Do not create a public Function URL.
6. Set the Lambda ARN as the skill endpoint in the Alexa Developer Console.
   When using the SAM template, deploy the prepared ZIP; `sam build` is not needed for this package.

The SAM template configures the same environment variables and restricted invocation permission.
Do not place secret values in shared commands, shell history or shared configuration files.

The Lambda timeout limits backend execution. It does not extend Alexa's approximately eight-second response window.

## 3. Import language models and icons

Add these skill locales. Import the corresponding file from `interactionModels/custom/` into the JSON editor,
save it and build each language model.

| Locale | File | Invocation name |
| --- | --- | --- |
| English (US) | `en-US.json` | flow blox |
| English (UK) | `en-GB.json` | flow blox |
| German | `de-DE.json` | flow blox |
| French | `fr-FR.json` | flow blox |
| Japanese | `ja-JP.json` | フローブロックス |
| Spanish (Spain) | `es-ES.json` | flow blox |

The models share intent and slot names but use localized carrier phrases.
Custom project configuration is not translated.
Missing or unsupported request locales fall back to English backend text.
Actual Alexa speech recognition still requires a corresponding language model.

Replace the entire model when importing a correction.
Text, numeric and boolean replies use distinct `TextAnswer`, `NumberAnswer` and `BooleanAnswer` slots.
Use the matching updated Lambda package.

The manifest includes localized store descriptions and relative references to both fbx icons.
For manual console setup, upload the files under `assets/images/`.
To prepare a configured package copy, run this from the repository with your actual values:

    powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Prepare-AlexaLiveTest.ps1 -LambdaArn "arn:aws:lambda:eu-west-1:123456789012:function:flowblox-alexa" -PrivacyPolicyUrl "https://www.flowblox.net/YOUR-PRIVACY-PAGE"

Replace both example values. The script refuses to overwrite an existing output directory.
It does not publish the skill or create AWS resources.
Manual console import is sufficient for development testing; provide a public privacy policy before submission.

## 4. Pair and test locally

1. Start the current flowblox WebServer with available local ports.
   During the initial smoke test another WebSocketService occupied 9001/9002; choose different ports if that conflict remains.
2. Open Connect a voice assistant in the web app and select the public HTTPS relay endpoint.
   Connections are outbound; router port forwarding is unnecessary.
3. Request a code. In the Alexa Developer Console, open Test and select Development.
   Choose the matching simulator language, then enter "open flow blox", followed by "connect with code" and your code.
4. Compare Alexa's returned code with the web app and confirm locally.
   "Check the connection" should confirm successful pairing.
5. Use a harmless test project with a saved profile and an enabled command.
   Only explicitly permitted fields can receive voice input. Secret fields remain excluded.

To test a German Echo, add and build the German model first.
For a development skill, use an Echo registered to the developer account and a matching device language.
The simulator also supports typed requests directly in the browser.
Saving skill details or enabling Development testing does not publish the skill.

## 5. Acceptance checks in the simulator and on Echo

- Known command: localized startup acknowledgement and a visible execution in the web app.
- Custom command and question: unchanged project-local wording.
- Missing required field: custom or default question, followed by a continuing answer dialog.
- Empty optional field, `false` and `0`: no unnecessary question.
- Early validation failure: no success acknowledgement.
- Flow running longer than two seconds: brief acknowledgement after the launch phase; results remain in the web app.
- Offline WebServer: no success acknowledgement; expired waiting requests do not start after reconnect.
- Disconnect: the old Alexa binding no longer grants access.

The relay waits five seconds; the local launch phase lasts up to two seconds.
A started flow may continue for longer.
After startup acknowledgement, the skill uses guided fire-and-forget.
Custom commands captured through SearchQuery remain subject to actual speech recognition;
local tests do not replace the Amazon model build or device test.

## References

- [Multilingual skills](https://developer.amazon.com/en-US/docs/alexa/custom-skills/develop-skills-in-multiple-languages.html)
- [Skill manifest and icon sizes](https://developer.amazon.com/en-US/docs/alexa/smapi/skill-manifest.html)
- [AMAZON.SearchQuery](https://developer.amazon.com/en-US/docs/alexa/custom-skills/slot-type-reference.html)
- [Response deadline](https://developer.amazon.com/en-US/docs/alexa/custom-skills/send-the-user-a-progressive-response.html)