# Application creation state inventory

Baseline [#252](https://github.com/mosesparadise/OpenIdentityAdmin/pull/252). Source names below are relative to [Applications](../../src/frontend/IdentityPlatform.Admin.Ui/Features/Applications). Tests start in [Admin.Ui](../../src/frontend/IdentityPlatform.Admin.Ui/tests) and [administrator browser tests](../../tests/aspire/IdentityPlatform.Administrator.Tests/Features/Browser).

| State | Owner and current behavior | Review and verification |
| --- | --- | --- |
| Entry and return | Editor/ApplicationsWorkspace.tsx gates entry on a live session, omits creation from retired applications and restores focus through focus.ts. ApplicationsPanel.tsx reads the list separately. | T003, T014. Check anonymous, loading, empty, denied and unavailable list states with ApplicationPresentationBrowserTests and ApplicationListBrowserTests. |
| Draft | Editor/CreateForm.tsx offers eight profiles. Changing type resets several values silently. Guidance follows inputs. CreateFields also serves existing registrations. | T002, T004–T006. Check every field set and keyboard selection. Recheck edit, clone and replacement. |
| Invalid | Editor/input.ts validates a copy of the draft. The focused summary links to controls, but errors remain as values change. | T007–T008, T014. Check labels, descriptions and links in both directions with editor.test.mjs and ApplicationEditorBrowserTests. |
| Waiting | Editor/controller.ts starts one operation, obtains antiforgery and fences dispatch with the original deadline. | T009. EditorRecoveryBrowserTests and editor.test.mjs cover stop, expiry, duplicate submissions and late replies. |
| Failure | Editor/ProblemView.tsx distinguishes forbidden, conflict, stale, unavailable and unknown outcomes. The heading takes focus separately from the cause. | T010, T019. Check announcements and safe next steps with no automatic retry. |
| Confirmed without secret | Browser, native, device and both public-key profiles lead to details. A key registration can be classified as an update after the details disappear. | T011–T012. Distinguish creation from ordinary reads and later key replacement. |
| One-time disclosure | Web, PAR web and shared-secret machine registrations use Editor/DetailsView.tsx. Copy guidance is bound to the textarea, the one-time warning is separate. | T013–T014. Check the warning, explicit hide, expiry and page exit without capturing the value. |
| Acceptance | Existing journeys exercise real creation and negative cases, but test duration is not a trained administrator measurement. | T015–T020. Preserve browser, viewport, manual and timing evidence separately. |

Architecture, test and UX reviewers independently identified the boundaries above. Preserve all existing permission and disclosure behavior. Add coverage for keyboard entry, corrections and confirmed outcomes. The [previous register](../../docs/engineering/interface-inventory.md) covers the rest of M09-A.

EditorRecoveryJourney and EditorRecoveryView already check heading focus and activation of a directly focused client ID link. The remaining keyboard work includes natural Tab from the summary, associated help and error text, then disclosure, hide and return without a pointer.

See the [profile and input matrix](../../docs/operations/application-creation.md) for registration choices and disclosure differences.
