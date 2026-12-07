# Ordinary user claim assignment

## Configure the management API

The default catalogue is empty. To offer Department as an administrative attribute, add this section to the management API configuration. Each API replica enforces its own current configuration. A catalogue change takes effect across the deployment when every replica has received it. A review from one replica can be submitted to another only if the effective choices and account version still match.

```json
{
  "UserClaims": {
    "Catalogue": {
      "department": ["Operations", "Support"]
    }
  }
}
```

The equivalent environment keys are `UserClaims__Catalogue__department__0` and `UserClaims__Catalogue__department__1`. Configure up to 16 attributes with up to 16 choices each. Each key begins with a lowercase ASCII letter and can contain lowercase ASCII letters, digits and hyphens, up to 32 characters. Each value is a nonempty string of up to 64 characters with no leading or trailing whitespace or control characters. Identity, protocol and administrator permission names are reserved. Choices within an attribute must also be distinct when compared without regard to case.

## Assign an attribute

In **Users**, open **Manage claims** for the account. Select an attribute and value, review the pair, then confirm. An administrator with `users.write` can also enter a known account ID when they lack `users.read` for directory search. A write requires recent MFA. A stale review requires reloading the account and choosing again. A user can hold multiple distinct values for an attribute.

Assigned pairs are stored as native user claims under the `identityplatform.user.` prefix. The management editor returns only pairs currently offered by its catalogue. Removing a choice from the configuration hides any previous assignment of that value and preserves the stored record. Restoring the same choice makes the stored assignment visible again. The catalogue grants no administrative permissions and publishes no new claims to clients.

## Hosted acceptance

The feature merged at `1c14c351` with the same source tree as the verified head `cb304d8b`. All 149 verification jobs passed. [PR #191](https://github.com/mosesparadise/OpenIdentityAdmin/pull/191) · [Final acceptance](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146625838644) · [Per-module coverage](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146623710728)

| Check | PostgreSQL | SQL Server |
| --- | --- | --- |
| Accounts, 58 authentication and 20 administration cases per provider | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286234) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286308) |
| Managed application disclosure, including tokens and UserInfo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286380) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286353) |
| Provider and migrations | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286015) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602285965) |
| Accounts in Chromium | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602429007) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602429011) |
| Accounts in WebKit | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602429420) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602429094) |
| Deployed Aspire LocalDemo | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286099) | [Passed](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602286157) |

The account scenarios preserve legacy native claims that are outside the catalogue. The browser scenarios cover keyboard cancellation, a competing assignment, rejection of the stale review, and assignment after reloading. The managed application test seeds an ordinary account with a private attribute before consent and checks its issued tokens and UserInfo.

The protected Scalar and Swagger UI viewers use the same permission-filtered contract. Contract assertions check bearer and cookie authentication, the conditional write and its dedicated browser proof. [Core contracts](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602427514) · [Chromium viewers](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602427424) · [WebKit viewers](https://github.com/mosesparadise/OpenIdentityAdmin/actions/runs/47811230406/job/146602427469)

Local verification passed all 2,435 host tests, 179 Admin UI tests, 65 core API contract tests and 47 JavaScript contract tests. The TypeScript declarations and seven frontend assets reproduced from their inputs. The local PostgreSQL attempt stopped at Docker container creation because its filesystem was full. The hosted runs above exercised both database providers.
