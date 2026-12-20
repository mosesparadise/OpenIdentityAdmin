# Design review

JWKS cannot describe encryption, wrapping or configured activation. A shared last-writer row would conceal mixed rollouts. A single writer per dedicated operator-controlled directory keeps secret material isolated and avoids new network trust. The API consumes a read-only mount. Filesystem integrity and clock synchronization are prerequisites. A compromised writer can misstate inventory. The report never authorizes issuance or retirement.
