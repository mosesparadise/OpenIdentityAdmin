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

## Verification

The provider, browser, contract and publication checks are tracked in the [task list](tasks.md).
