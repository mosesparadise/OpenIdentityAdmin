# Time a trained administrator creating an application

**Human assessment pending.** [NFR-09](../../docs/approved-v0.2/00-prd.md) gives a trained administrator five minutes to create an application. This procedure measures one completion from a signed-in Applications workspace. Keep all attempts, including failures and assisted runs.

## Prepare a safe exercise

Use an isolated test deployment with disposable data. Confirm a trained administrator can sign in with the required permissions. Have an approved test secret store ready. Give the participant a new case-sensitive client ID, a display name, an exact HTTPS callback for an approved test application and a future UTC expiry accepted by the environment. Use a fresh ID for each attempt. Do not include real customer identifiers. Give the same task and access to the [profile guide](../../docs/operations/application-creation.md) to each participant.

Read this prompt before starting.

> Register the supplied confidential web application for server-side sign-in. Use the supplied callback and expiry. Leave sign-out unconfigured. Tell me when the application is created, then store the secret securely and hide it.

## Run and score

1. Start signed in on **Applications** with **Create application** enabled, the form closed and the task card available. Start an independent stopwatch at the start signal, before activating the button.
2. Include reading, profile choice, corrections, submission and server response. Keep the timer running during mistakes. Record any coaching. Do not read values aloud, take screenshots or record the session.
3. Stop when the participant reaches the focused **Application created** confirmation. Verify the intended registration in the test workspace. A spinner, an uncertain response or a list entry alone does not complete the timed task. If uncertain, end the attempt and reconcile the registration before any further submission.
4. Let the participant store the one-time value and activate **I’ve saved it — hide secret**. Verify the output disappears and focus returns to **Application details**. Record this handling outcome separately. Clear clipboard contents in accordance with local policy and dispose of the test environment.
5. Record a correct unaided completion in 300 seconds or less as meeting the time target for that attempt. Record slower completions, interruptions, assistance and failures separately. Report all results for review. An unsafe disclosure requires investigation regardless of time.

| Build and date | Anonymous run | Training confirmed | Browser, input and assistive technology | Elapsed seconds | Correct and unaided | Stored and hidden | Outcome or barrier |
| --- | --- | --- | --- | ---: | --- | --- | --- |
| Pending | — | — | — | — | — | — | No participant result |

## Separate automation control

[EditorRecoveryJourney.RegisterAsync](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser/EditorRecoveryJourney.cs) uses the test runner’s monotonic stopwatch because the browser clock is fixed for the authority test. It starts after the action becomes enabled and stops after the focused confirmation. The runner reports only elapsed milliseconds before reading the generated value. This control excludes human reading, decision-making and secret handling. It has no five-minute assertion.

In the repository browser test environment with the test HTTPS trust, browser binaries and disposable database providers available, run each engine from the repository root.

```bash
for engine in chromium webkit
do
  IDENTITY_TEST_BROWSER="$engine" dotnet test --project tests/aspire/IdentityPlatform.Administrator.Tests \
    --filter 'FullyQualifiedName~Given_AuthenticatedEditor_When_CurrentPermissionsOrOriginalAuthorityExpire' \
    --parallel none --report-trx --results-directory "$PWD/artifacts/timing/$engine" || exit 1
done
```

Require both provider cases to pass in each run. Record only the provider, engine and numeric value after “Automated creation to focused confirmation, elapsed milliseconds”. Never publish the raw report as usability evidence.

### Automated observations for T018

One local run per combination on the T018 changes based on 193d33ca. All four complete tests passed. The times below cover only the scripted registration interval. A single sample per combination cannot establish a performance distribution.

| Engine | PostgreSQL (ms) | SQL Server (ms) |
| --- | ---: | ---: |
| Chromium | 1,076 | 1,663 |
| WebKit | 907 | 1,353 |
