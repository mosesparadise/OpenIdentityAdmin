export const validation = {
  enabled: "Choose whether the entry is enabled.",
  name: "Enter a unique supported identifier. System names are reserved.",
  displayName: "Enter a display name of 1–200 characters.",
  owner: "Enter an owner or team of 1–200 characters.",
  consentText: "Enter clear consent text of 1–500 characters.",
  kind: "Choose an identity or API scope.",
  audienceId: "Choose an audience.",
  email: "The email scope must be an identity scope sharing email and its verification status."
} as const;
