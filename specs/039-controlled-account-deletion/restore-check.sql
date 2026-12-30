-- Parameters: immutable @subject (text) and externally witnessed @completed (integer 0 or 1).
-- Substitute only the provider's fixed ordinal collation for __ORDINAL__.
WITH live_profile AS (
    SELECT CAST("IsEnabled" AS integer) AS enabled
    FROM "platform"."AspNetUsers"
    WHERE "Id" = @subject AND CONCAT("Id", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
), retained_job AS (
    SELECT "State" AS state
    FROM "platform"."AccountDeletionJob"
    WHERE "SubjectId" = @subject AND CONCAT("SubjectId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
), owned_authorization AS (
    SELECT "Id", "Status", "Properties", "Scopes" FROM "platform"."OpenIddictAuthorizations"
    WHERE "Subject" = @subject AND CONCAT("Subject", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
)
SELECT CASE
    WHEN @completed IS NULL OR @completed NOT IN (0, 1) THEN 'invalid-checkpoint'
    WHEN NOT EXISTS (
        SELECT 1 FROM "platform"."ClosedAccountSubject"
        WHERE "SubjectId" = @subject AND CONCAT("SubjectId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
    ) THEN 'missing-closure'
    WHEN EXISTS (SELECT 1 FROM live_profile WHERE enabled = 1) THEN 'active-profile'
    WHEN EXISTS (SELECT 1 FROM retained_job WHERE state IN (0, 2)) THEN
        CASE WHEN @completed = 1 THEN 'completion-regressed'
             WHEN EXISTS (SELECT 1 FROM live_profile WHERE enabled = 0) THEN 'match'
             ELSE 'missing-pending-profile' END
    WHEN EXISTS (SELECT 1 FROM retained_job WHERE state <> 1) THEN 'unknown-job-state'
    WHEN EXISTS (SELECT 1 FROM live_profile) THEN 'remaining-profile'
    WHEN EXISTS (
        SELECT 1 FROM "platform"."LocalIdentitySession"
        WHERE "UserId" = @subject AND CONCAT("UserId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
    ) THEN 'remaining-session'
    WHEN EXISTS (
        SELECT 1 FROM "platform"."LoginInteraction"
        WHERE "CompletedUserId" = @subject AND CONCAT("CompletedUserId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
        UNION ALL SELECT 1 FROM "platform"."ManagedLoginInteraction"
        WHERE "UserId" = @subject AND CONCAT("UserId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
        UNION ALL SELECT 1 FROM "platform"."AdministratorIssuerContinuation"
        WHERE "UserId" = @subject AND CONCAT("UserId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
        UNION ALL SELECT 1 FROM "platform"."RecoveryRequest"
        WHERE "UserId" = @subject AND CONCAT("UserId", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|')
    ) THEN 'remaining-interaction'
    WHEN EXISTS (
        SELECT 1 FROM owned_authorization
        WHERE ("Status" IN ('valid', 'inactive') OR "Properties" IS NOT NULL OR "Scopes" IS NOT NULL)
    ) THEN 'remaining-authorization'
    WHEN EXISTS (
        SELECT 1 FROM "platform"."DevicePollingWindow" AS polling
        INNER JOIN owned_authorization AS grant_row
            ON polling."NativeAuthorizationId" = grant_row."Id" COLLATE __ORDINAL__
           AND CONCAT(polling."NativeAuthorizationId", '|') COLLATE __ORDINAL__ = CONCAT(grant_row."Id", '|')
    ) THEN 'remaining-device-window'
    WHEN EXISTS (
        SELECT 1 FROM "platform"."OpenIddictTokens"
        WHERE (("Subject" = @subject AND CONCAT("Subject", '|') COLLATE __ORDINAL__ = CONCAT(@subject, '|'))
               OR "AuthorizationId" IN (SELECT "Id" FROM owned_authorization))
          AND ("Status" IN ('valid', 'inactive') OR "Properties" IS NOT NULL OR "Payload" IS NOT NULL OR "ReferenceId" IS NOT NULL)
    ) THEN 'remaining-token'
    ELSE 'match'
END AS outcome
