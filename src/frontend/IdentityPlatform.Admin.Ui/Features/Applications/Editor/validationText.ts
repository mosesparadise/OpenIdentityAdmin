/** English instructions shared by registration and maintenance validators. */
export const validation = {
  clientId: "Enter 1–100 characters without whitespace or control characters.",
  displayName: "Enter a name of 1–200 characters without control characters.",
  callbacks: "Enter 1–10 different, exact HTTPS callbacks, one per line, without spaces, credentials or fragments.",
  expiry: "Enter a future UTC date and time as YYYY-MM-DDTHH:mm:ssZ.",
  signOut: "Enter a separate HTTPS URL without a query or fragment.",
  registrationSize: "The registration exceeds the 32 KiB request limit.",
  machineCallbacks: "Machine clients cannot register callback URLs.",
  nativeCallbacks: "Use an exact HTTPS callback on a DNS name associated with your native application.",
  signOutCollision: "Use a sign-in callback separate from the sign-out return URL.",
  editSize: "The change exceeds the 32 KiB request limit.",
  kid: "Enter a public key ID of 1–128 ASCII characters.",
  modulus: "Enter the public modulus of an RSA key of at least 3072 bits.",
  exponent: "Enter the unpadded base64url public exponent.",
  origins: "Enter 1–10 distinct HTTPS origins, one per line. Omit the path and trailing slash.",
  keyReplacement: "Confirm that the current key will stop authenticating.",
  replacement: "Confirm that the current secret will stop working immediately.",
  reason: "Choose a listed reason.",
  lifecycle: "Confirm the lifecycle change before continuing.",
  retirement: "Confirm permanent retirement before continuing.",
  cloneIdentity: "Choose a client ID different from the source application.",
  clone: "Confirm the reviewed configuration and new credential before cloning."
} as const;
