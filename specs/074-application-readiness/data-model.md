# UI state and ownership

RegistrationType is a closed choice. Draft is local form state. Errors key the visible controls. A checked submission carries a single operation and its original deadline. A response may supply public details, a one-time credential or a bounded failure. Treat missing responses after dispatch as uncertain. Never infer success from a draft.

Static English resources may contain field names, instructions and status text. Keep identifiers, entered values, request bodies, credentials and response state out of those resources. Preserve the controller's lifetime and visibility cleanup. Do not introduce persistence or telemetry.
