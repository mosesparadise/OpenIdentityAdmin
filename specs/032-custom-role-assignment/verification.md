# Ordinary role membership verification

| Requirement | Scenario and evidence |
| --- | --- |
| FR-05, FR-06 | MembershipHttpTests exercises both transports on PostgreSQL and SQL Server. The race starts from one ETag and two proposed roles. It checks one 200, one 412, the exact native edge, stamp rotation and the correlated user and role audit records. |
| FR-06, NFR-11 | Failure during the second audit save must roll back the first audit, both native stamps and the membership. A 63-role target can accept one addition. Further requests preserve the full 64-role set. |
| FR-05, privileged identity controls | Read-only grants, stale MFA, self, reserved roles and the manifest-bound pilot are checked independently. Permission claims on custom roles invalidate the association. Ordinary claims and legacy display names are preserved. |
| FR-11, FR-16 | Native contract assertions check the closed request, assigned role, complete response, permission, MFA and grant-based visibility. Generated browser checks verify the two required write headers. Both Scalar and Swagger UI consume these same documents. |
| NFR-12 | The shipped Users editor displays assigned roles, accepts an exact custom role ID and refreshes the complete set. UserProfileBrowserJourney checks the conditional POST and reopens the editor to find the persisted edge. LocalDemo runs the same steps on the deployed graph. |
| NFR-11 | Frontend cases exercise malformed, stale and foreign observations, late antiforgery proof, exact additive receipts and one POST per user action. The reviewed test inventory binds three provider scenarios per provider. |

Architecture and test review identified the pilot’s zero-membership requirement, existing custom-role claim validation, independent membership editor access, and the need to verify native stamp rotation and rollback. The implementation protects the manifest-bound subject, checks claim types in one bounded query for existing roles, and accepts a known user ID when directory access is denied. Stamp assertions use one-way fingerprints.

The first deployed PostgreSQL journey confirmed the membership POST and receipt, then timed out reopening the user after returning to the directory. The Back button forwarded a React click event to the parent’s optional status-message argument. The corrected button invokes the completion callback with no argument. The deployed regression closes and reopens the editor and requires the persisted role.
