# M09-F verification history

[Tasks](tasks.md) · [Requirement matrix](requirements.md) · [Reproduction](quickstart.md)

Record actual checks, scope, review changes and residual decisions. Passing a change's selected checks does not establish release acceptance.

- T001 · FR-01–25, NFR-01–14. The [requirement matrix](requirements.md) reconciles 39 approved rows, including 38 R1 obligations. Architecture, test and compliance review expanded browser scope for FR-09/17/21 and NFR-14, clarified private assignments and FR-25, and rejected ambiguous allocations and duplicate prompts. Passed 183 local checks including seven matrix cases and checked 124 feature references. No candidate pass inferred.

### T001 verification interruption and dependency correction

[Run 52812547758](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52812547758) for `f9a57da3c23a88c06621947926aca803ade817b6` did not qualify. Attempt 1 stalled awaiting coverage capacity and was cancelled. On the second attempt [Contracts core](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/52812547758/job/163633399349) failed before the remaining queue was cancelled. The live registry reported [GHSA-2xrw-5p2q-h55j](https://github.com/advisories/GHSA-2xrw-5p2q-h55j), a high-severity resource consumption issue affecting js-yaml 4.x before 4.3.3. Both the development documentation browser bundle and the separate build-time contract generator contained 4.3.2. Fix both even though the opt-in viewer serves fixed documents and the generator consumes repository inputs.

| SHA-256 evidence | Previous selection | Corrected selection |
| --- | --- | --- |
| [Generator lock](../../src/frontend/IdentityPlatform.Admin.Contracts/package-lock.json) | `df8d22c64ba79830b6ad366ca34408e84bb359eac050b4f83f9dfdbe1228bdda` | `f8cdbcc504d60fb04108c05380ecd878f7a42c5668c49fed14c7da171c0a7a8c` |
| Swagger [previous inventory](../../eng/contracts/vendor/swagger5341-dompurify351-inventory.json) and [replacement](../../eng/contracts/vendor/swagger5341-yaml433-inventory.json) | `03e37c63f08a5a6a30c4b8948f4869d606443bf614e8fe0a9df3ad3ce5471d01` | `2ac843db997dd94b435fe1f582258bce4b9f96e62f5748a455c1f750f33786a6` |

Verified registry signatures, archive integrity and the MIT notice for 4.3.3. Two clean [Swagger builds](../../eng/contracts/vendor/swagger5341-dompurify351/README.md) and two [package builds](../../eng/contracts/vendor/swagger-wrapper/README.md) matched. The [current selection](../../eng/contracts/vendor/activation-review-2026-12-30.json) includes the corrected bundle. The generator audit reported zero findings. The selected viewer query retained the previously reviewed Vite development server finding, whose affected server is absent from this profile. Preserve reassessment on asset, build or hosting changes. No deployment or release clearance follows from these checks.

The first incremental test served the old bundle because both DLLs had identical sizes and timestamps. Advancing the fixed ZIP timestamp made MSBuild copy the updated DLL on an ordinary rebuild. Architecture and security review updated current evidence links. Test review added rejection of a rehashed receipt omitting the YAML module. Locked restore, incremental build, all 65 core and 48 generator cases, reviewed assembly bytes, regeneration and live advisory gates passed. Firefox installation was blocked by the environment's download policy and remains required in hosted verification.

The five-host package, notice copy and embedded assets passed local validation. The release and supply-chain group ran 183 cases including eight scope cases also in the assurance group. The provenance test requires a committed input, so an isolated Git snapshot supplied the staged source. The first staging rehearsal lacked a release manifest. Repeating through the actual publisher produced a verifiable manifest. Chromium passed seven cases. WebKit used the workspace's headless WPE runtime after checking its libraries separately from GTK. The Scalar dark-mode case exceeded five seconds while other builds ran. All seven passed when run alone with unchanged assertions. Keep that observation for T012 and require fresh CI on the corrected head.
