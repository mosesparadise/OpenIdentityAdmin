# M09-A · Review and remaining evidence

Sixteen [journeys and resource tasks](tasks.md) are complete. Four tasks have engineering evidence and still require observations. The [verification record](verification.md) describes the tests, earlier failures, fixes and limits. A clean final run does not establish that intermittent failures are resolved.

| Task | Evidence | Remaining decision |
| --- | --- | --- |
| T017 | [Responsive layouts and visual candidates](visual-review.md) | Product review of light and dark appearances across states, with baseline decisions. |
| T018 | [Keyboard and accessibility tree checks](keyboard.md) | Keyboard and screen reader observations including real speech, recovery and native prompts. |
| T019 | [Spacing regressions and WCAG 2.2 worksheet](assessment.md) | Qualified manual assessment, scope, findings, exceptions and retests. |
| T020 | [Observer exercise](timing.md) | Actual trained administrator attempts, handling outcomes and review of all barriers. |

Continue tracking the [nightly and release browser evidence](../074-application-readiness/review.md), including Firefox. The [Scalar dependency remediation](../075-scalar-parser/verification.md) has separate release security requirements.

## Verified merges

Each row records a squash commit with the same file tree as the checked pull request head. Each has the preceding row as its sole parent after the first row. The final verification attempt for each listed change had 155 successful checks. T020 carries this record in its own pull request and requires its own verification.

| Item | Pull request | Main commit | Final verification |
| --- | --- | --- | --- |
| Scalar | [#273](https://github.com/mosesparadise/OpenIdentityAdmin/pull/273) | [21e15561](https://github.com/mosesparadise/OpenIdentityAdmin/commit/21e155618e7bc5b979c172f537162bd4a71a4862) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50942123341/attempts/1) |
| T001 | [#274](https://github.com/mosesparadise/OpenIdentityAdmin/pull/274) | [3106dee3](https://github.com/mosesparadise/OpenIdentityAdmin/commit/3106dee347ba0076d11a7c327cedd582cbff39a9) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50952991734/attempts/1) |
| T002 | [#275](https://github.com/mosesparadise/OpenIdentityAdmin/pull/275) | [46e7cea1](https://github.com/mosesparadise/OpenIdentityAdmin/commit/46e7cea18781218d5e06a73b4ca3fe920e43f74d) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/50977746511/attempts/1) |
| T003 | [#276](https://github.com/mosesparadise/OpenIdentityAdmin/pull/276) | [e2e9e673](https://github.com/mosesparadise/OpenIdentityAdmin/commit/e2e9e6732b5660025766bc7e1bb70ca588e91dce) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51001598516/attempts/2) |
| T004 | [#277](https://github.com/mosesparadise/OpenIdentityAdmin/pull/277) | [71112977](https://github.com/mosesparadise/OpenIdentityAdmin/commit/71112977bec425f413ef8c15b73bf48d9f1dd35f) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51040677297/attempts/1) |
| T005 | [#278](https://github.com/mosesparadise/OpenIdentityAdmin/pull/278) | [7db43a23](https://github.com/mosesparadise/OpenIdentityAdmin/commit/7db43a23ea574a89a747c0e404a6ef7332c877d2) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51142756066/attempts/1) |
| T006 | [#279](https://github.com/mosesparadise/OpenIdentityAdmin/pull/279) | [af8687d1](https://github.com/mosesparadise/OpenIdentityAdmin/commit/af8687d16aab28a96ad5365a71a3cf8ad9d997c9) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51172124159/attempts/1) |
| T007 | [#280](https://github.com/mosesparadise/OpenIdentityAdmin/pull/280) | [3a9521bf](https://github.com/mosesparadise/OpenIdentityAdmin/commit/3a9521bf639e46f7b581bbb8bb486e6a7337e977) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51191757349/attempts/1) |
| T008 | [#281](https://github.com/mosesparadise/OpenIdentityAdmin/pull/281) | [f1dc93a2](https://github.com/mosesparadise/OpenIdentityAdmin/commit/f1dc93a261dc0c1afd93c1286ad79a3a38c87378) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51215195825/attempts/1) |
| T009 | [#282](https://github.com/mosesparadise/OpenIdentityAdmin/pull/282) | [c2572afe](https://github.com/mosesparadise/OpenIdentityAdmin/commit/c2572afe62ba2affdeeb89687cd809d90e83aa1f) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51251878591/attempts/2) |
| T010 | [#283](https://github.com/mosesparadise/OpenIdentityAdmin/pull/283) | [946a12ad](https://github.com/mosesparadise/OpenIdentityAdmin/commit/946a12ad5cf472bf507c7a145c9a661a5319b048) | [Attempt 2](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51274503619/attempts/2) |
| T011 | [#284](https://github.com/mosesparadise/OpenIdentityAdmin/pull/284) | [11d5aad6](https://github.com/mosesparadise/OpenIdentityAdmin/commit/11d5aad60dcd283105999f20fa0bb8ec2a088607) | [Attempt 3](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51319758636/attempts/3) |
| T012 | [#285](https://github.com/mosesparadise/OpenIdentityAdmin/pull/285) | [90ee6060](https://github.com/mosesparadise/OpenIdentityAdmin/commit/90ee6060db66efc7291d89810a7e3a4a13f3696a) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51357807618/attempts/1) |
| T013 | [#286](https://github.com/mosesparadise/OpenIdentityAdmin/pull/286) | [ac777eda](https://github.com/mosesparadise/OpenIdentityAdmin/commit/ac777eda1ae93fa76a1c96396f1a1ac2def4cf47) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51375365725/attempts/1) |
| T014 | [#287](https://github.com/mosesparadise/OpenIdentityAdmin/pull/287) | [391f4b50](https://github.com/mosesparadise/OpenIdentityAdmin/commit/391f4b50e439df012c5dc65d07b89d295a851320) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51395010001/attempts/1) |
| T015 | [#288](https://github.com/mosesparadise/OpenIdentityAdmin/pull/288) | [ee2ee9f7](https://github.com/mosesparadise/OpenIdentityAdmin/commit/ee2ee9f735b5f740ab6226ead769d782704cb35c) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51432028476/attempts/1) |
| T016 | [#289](https://github.com/mosesparadise/OpenIdentityAdmin/pull/289) | [2849af5f](https://github.com/mosesparadise/OpenIdentityAdmin/commit/2849af5f7f650a6577444cb765a81a2cf3d31aae) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51473458226/attempts/1) |
| T017 | [#290](https://github.com/mosesparadise/OpenIdentityAdmin/pull/290) | [aac89237](https://github.com/mosesparadise/OpenIdentityAdmin/commit/aac89237295c76474fb04e969a104bbb67310944) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51511277659/attempts/1) |
| T018 | [#291](https://github.com/mosesparadise/OpenIdentityAdmin/pull/291) | [94a11c02](https://github.com/mosesparadise/OpenIdentityAdmin/commit/94a11c0224d73ec503824b939fa3cc66575fe471) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51523079636/attempts/1) |
| T019 | [#292](https://github.com/mosesparadise/OpenIdentityAdmin/pull/292) | [1d596a78](https://github.com/mosesparadise/OpenIdentityAdmin/commit/1d596a7837c78cd90e98c6d459532112e9a7a0ee) | [Attempt 1](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/51541631081/attempts/1) |
