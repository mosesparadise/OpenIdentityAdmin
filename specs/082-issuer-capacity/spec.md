# M09-C follow-up · Issuer capacity and token retention

[Approval](../../docs/approval.md) · [Reference requirements](../../docs/approved-v0.2/00-prd.md) · [Incoming assessment](../081-release-convergence/operations-review.md) · [Plan](plan.md) · [Tasks](tasks.md)

## Scenarios

1. A service can receive a single managed access token without taking a browser or device slot. A full machine pool must reject new machine issuance before publication while leaving interactive and administrator quotas intact. Count all retained rows, including expired and revoked records and those owned by retired applications. Preserve catalogue reservations, audit, current authorization and online revocation. FR-01/02/03/09/12/17, NFR-02/03/05/10.
2. The issuer admits sustained authenticated exchanges within finite bounds on each peer. An unknown caller, failed or cancelled exchange, other grant or forged request cannot earn extra attempts. Preserve request limits, concurrency, deadlines, authentication, transaction boundaries and safe errors. FR-01/02/03/09/12, NFR-04/05/08.
3. An operator can distinguish a blocked configuration from one requiring measurement. Check historical occupancy, warm-up, peer distribution and the measured window independently. Exercise overload, rollback, revocation, disablement and unaffected controls against each database. FR-09/17/21/24, NFR-02–05/08/11.
4. A release reviewer can reproduce the evidence, distinguish component tests from deployment results and see remaining risks, including the expiring migration fixture exception. FR-21/22/25, NFR-10–12/14.

## Clarified scope

The owner selected twenty sequential engineering items starting with capacity and token retention. Keep the approved workload and evidence gates. Use the existing confidential machine exchange as the first measured grant. Report its mix explicitly. Do not extrapolate to refresh or authorization code traffic. Keep R1 internal. No record disposal, production operation, new identity trust, legal retention determination or certification is authorized.
