import { useEffect, useRef, useState } from "react";

/** Move to the error summary on submission and leave the cursor in place on correction. */
export function useFieldErrors<Field extends string>() {
  type Errors = Partial<Record<Field, string>>;
  const [errors, setErrors] = useState<Errors>({});
  const summary = useRef<HTMLDivElement>(null);
  const focusSummary = useRef(false);
  useEffect(() => {
    if (focusSummary.current) {
      summary.current?.focus();
      summary.current?.scrollIntoView({ block: "center" });
    }
    focusSummary.current = false;
  }, [errors]);
  function report(problems: Errors) {
    focusSummary.current = Object.keys(problems).length > 0;
    setErrors(problems);
  }
  return { errors, setErrors, summary, report };
}
