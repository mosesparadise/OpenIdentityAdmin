# T020 · Five-minute administrator exercise

**No participant observations yet.** NFR-09 addresses the trained administrator's complete task. The [exercise instructions and prompt](../074-application-readiness/timing.md) define the common setup and scoring. Use the same task and [profile guide](../../docs/operations/application-creation.md) for every participant.

## Observer setup

Use a disposable deployment. Have the approved secret store ready. Supply a new synthetic client ID and display name, the approved test HTTPS callback and a valid future UTC expiry on a separate task card. Do not put these values in the results. Read the prompt before timing.

> Register the supplied confidential web application for server-side sign-in. Use the supplied callback and expiry. Leave sign-out unconfigured. Tell me when the application is created, then store the secret securely and hide it.

Use a **separate observer device** with an independent stopwatch. Switching tabs in the participant's browser can clear the one-time secret. An optional [offline stopwatch](observer.html) is included. Save the raw HTML file and open it locally on the observer device. It needs JavaScript and works without a server. It has no text inputs, storage, clipboard access or connection to the application. The page holds one attempt in memory. Keep the device awake and the page visible.

## Conduct one attempt

1. Confirm the participant is trained and signed in, on Applications, with the form closed and Create application enabled. Prepare a blank anonymous result row before starting. At the signal press **Start timing** before the participant activates Create application.
2. Keep timing through reading, decisions, errors, corrections and response delays. Record any assistance. There is no pause or automatic stop at five minutes. Do not film, take screenshots, read secrets aloud or retain private information.
3. Choose **Stop at focused confirmation** when the participant reaches the focused Application created heading. Do not stop for a spinner or list entry. If confirmation never arrives, choose the reason the attempt ended. For an uncertain outcome, reconcile the original request using the [registration lookup steps](../../docs/operations/application-creation.md#check-the-original-client-id) before any further submission.
4. Observe storage in the approved test store, hiding of the secret and focus return to Application details without inspecting the value. Verify the intended registration. Score handling separately from elapsed time. Follow the incident procedure immediately for any unsafe disclosure, regardless of speed. Clear clipboard contents and dispose of test data under local policy.
5. Record all observations below **before closing or reloading**. Leave unknowns explicitly unconfirmed. Record lost observations and interruptions even if the stopwatch was closed. Preserve failures and coached runs. A later successful run never replaces an earlier attempt.

The stopwatch compares the unrounded monotonic interval to 300 seconds inclusive. It displays seconds rounded up to the next millisecond. Training, correct registration and unaided completion must all be confirmed for a focused, reliable attempt to meet the timing target. Storage, hiding, focus and disclosure are recorded independently. Hiding the observer page ends an active attempt as interrupted. A backwards interval or more than one second of disagreement with the device clock invalidates timing. The drift check is a tool safeguard. Record known disruptions manually even if both clocks agree.

## Anonymous record

Use a private worksheet and repeat both rows with the same anonymous run label. Avoid participant names, identifiers, application details and raw browser evidence. Summarize the distribution of outcomes and barriers for review. No automated aggregate approval is defined.

| Run | Build and date | Provider, browser, input and assistive technology | Trained | Stop reason and seconds | Correct | Unaided | Timing outcome |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Pending | | | | | | | |

| Run | Stored | Hidden | Focus returned | Unsafe disclosure | Barrier or follow-up reference |
| --- | --- | --- | --- | --- | --- |
| Pending | | | | | |

## Rehearsal evidence

The [observer checks](check-observer.cjs) load the local file, block HTTP requests and use a controlled clock for ten scenarios per engine. They cover the inclusive boundary, fractional overruns, assistance, missing observations, incorrect registration, handling, duplicate actions, backgrounding and clock anomalies. After the [browser setup](keyboard.md), run from the repository root.

```bash
node specs/076-interface-journeys/check-observer.cjs "$IDENTITY_TEST_BROWSER"
```

On 24 December 2026 Chromium 153.0.8010.12 and WebKit 26.6 passed all ten scenarios each and a separate real-clock smoke check. WebKit initially blocked the local file in offline emulation. The final test intercepts HTTP and checks for unexpected requests in both engines. The page's content security policy also blocks network connections. When editing the inline script, update its SHA-256 content security policy hash and rerun both engines.

## Separate automated registration control

On 24 December 2026 the [automated control](../074-application-readiness/timing.md#separate-automation-control) ran against the application tree at [1d596a78](https://github.com/mosesparadise/OpenIdentityAdmin/commit/1d596a7837c78cd90e98c6d459532112e9a7a0ee). Both provider cases passed in each engine. Only the automated interval between the enabled action and focused confirmation is shown, excluding human reading and decisions, secret storage and the rest of the authority test. One run per combination cannot establish a performance distribution or score the human exercise.

| Engine | PostgreSQL (ms) | SQL Server (ms) |
| --- | ---: | ---: |
| Chromium | 3,094 | 4,012 |
| WebKit | 2,690 | 2,263 |
