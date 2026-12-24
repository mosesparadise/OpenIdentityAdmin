import { useState } from "react";
import { Button } from "../../Components/Button";
import { NativeSelect } from "../../Components/NativeSelect";
import { useFieldErrors } from "../../Components/useFieldErrors";
import { draft, validate, type Kind, type Details, type Draft, type Errors, type Page } from "./input";
import { entries, fields, labels } from "./english";

/** Collects catalogue policy without submitting an editor change from audience search. */
export function CatalogueForm({ kind, base, audiences, choicesSearch = "", choicesError, searchAudiences, submit, cancel }: {
  kind: Kind; base?: Details; audiences?: Page; choicesSearch?: string; choicesError?: string; searchAudiences: (search: string) => void;
  submit: (value: Draft) => Promise<Errors>; cancel: () => void;
}) {
  const [value, setValue] = useState(() => draft(base)), [search, setSearch] = useState("");
  const [selectedName, setSelectedName] = useState(base && "audienceId" in base ? base.resource : null);
  const { errors, setErrors, summary, report } = useFieldErrors<keyof Draft>();
  const entry = entries[kind], hasErrors = Object.keys(errors).length > 0;
  const lookup = kind === "scope" && value.kind === "api";
  function correct(change: Partial<Draft>) {
    const next = { ...value, ...change };
    setValue(next);
    if (hasErrors) setErrors(validate(kind, next).errors);
  }
  const field = (name: Exclude<keyof Draft, "enabled">, hint = false) => ({
    id: `catalogue-${name}`, value: value[name], name,
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) => correct({ [name]: event.target.value }),
    "aria-invalid": !!errors[name],
    "aria-describedby": [hint && `catalogue-${name}-help`, errors[name] && `catalogue-${name}-error`].filter(Boolean).join(" ") || undefined });
  const error = (name: keyof Draft) => errors[name] && <p className="field-error" id={`catalogue-${name}-error`}>{errors[name]}</p>;
  return <>
    {lookup && <form id="catalogue-lookup" onSubmit={event => { event.preventDefault(); searchAudiences(search); }} />}
    <form className="application-editor-form" noValidate autoComplete="off" onSubmit={async event => { event.preventDefault(); report(await submit(value)); }}>
      {hasErrors && <div role="alert" tabIndex={-1} ref={summary} className="editor-notice"><h3>{fields.review}</h3>
        <ul>{(Object.keys(errors) as (keyof Draft)[]).map(key => <li key={key}><a href={`#catalogue-${key}`}>{key === "name" ? entry.name : labels[key]}: {errors[key]}</a></li>)}</ul></div>}
      <div><label htmlFor="catalogue-name">{entry.name} {fields.required}</label>
        <input {...field("name", true)} required readOnly={!!base} spellCheck={false} maxLength={kind === "scope" ? 100 : 200} />
        <p id="catalogue-name-help">{fields.identifier}</p>{error("name")}</div>
      <div><label htmlFor="catalogue-displayName">{labels.displayName} {fields.required}</label>
        <input {...field("displayName")} required maxLength={200} />{error("displayName")}</div>
      {kind === "audience" ? <div><label htmlFor="catalogue-owner">{labels.owner} {fields.required}</label>
        <input {...field("owner")} required maxLength={200} />{error("owner")}</div> : <>
        <div><label htmlFor="catalogue-kind">{labels.kind}</label><NativeSelect {...field("kind", true)} disabled={!!base}
          onChange={event => { setSelectedName(null); correct({ kind: event.target.value, audienceId: "", disclosure: "none" }); }}>
          <option value="api">{fields.api}</option><option value="identity">{fields.identity}</option></NativeSelect>
          <p id="catalogue-kind-help">{fields.fixed}</p>{error("kind")}</div>
        <div><label htmlFor="catalogue-consentText">{labels.consentText} {fields.required}</label>
          <textarea {...field("consentText", true)} rows={3} maxLength={500} required />
          <p id="catalogue-consentText-help">{fields.describe}</p>{error("consentText")}</div>
        {lookup ? <div>
          <label htmlFor="catalogue-audienceSearch">{fields.find}</label>
          <div className="actions">
            <input form="catalogue-lookup" id="catalogue-audienceSearch" aria-describedby="catalogue-audienceId-help" value={search} maxLength={100} autoComplete="off" onChange={event => setSearch(event.target.value)} />
            <Button form="catalogue-lookup" type="submit" secondary>{fields.search}</Button>
          </div>
          <label htmlFor="catalogue-audienceId">{labels.audienceId} {fields.required}</label>
          <NativeSelect {...field("audienceId", true)} required onChange={event => {
            const audienceId = event.target.value;
            setSelectedName(audiences?.items.find(item => item.id === audienceId)?.name ?? null);
            correct({ audienceId });
          }}>
            <option value="">{fields.select}</option>
            {value.audienceId && !audiences?.items.some(item => item.id === value.audienceId) &&
              <option value={value.audienceId}>{selectedName ?? value.audienceId} {fields.outside}</option>}
            {audiences?.items.map(item => <option key={item.id} value={item.id} disabled={!item.enabled}>{item.displayName} · {item.name} {!item.enabled && fields.disabled}</option>)}
          </NativeSelect>
          <div id="catalogue-audienceId-help">
            {value.audienceId && selectedName && <p className="selected-resource">{fields.selected} <bdi>{selectedName}</bdi></p>}
            <div role="status">
              {choicesError ? fields.unavailable : !audiences ? fields.loading : !audiences.items.length ? fields.empty :
                audiences.hasMore ? fields.more : <>{fields.matches} ({audiences.items.length})</>}
              {search !== choicesSearch && <p>{fields.pending}</p>}
            </div>
          </div>{error("audienceId")}</div>
          : <div><label htmlFor="catalogue-disclosure">{labels.disclosure}</label><NativeSelect {...field("disclosure", true)}>
            <option value="none">{fields.none}</option><option value="email">{fields.email}</option></NativeSelect>
            <p id="catalogue-disclosure-help">{fields.exclusions}</p>{error("disclosure")}</div>}
      </>}
      <label className="catalogue-check"><input id="catalogue-enabled" type="checkbox" checked={value.enabled} aria-invalid={!!errors.enabled}
        aria-describedby={errors.enabled ? "catalogue-enabled-error" : undefined} onChange={event => correct({ enabled: event.target.checked })} /> {labels.enabled}</label>{error("enabled")}
      <p>{fields.mfa}</p>
      <div className="actions"><Button type="submit">{base ? fields.save : entry.create}</Button><Button type="button" secondary onClick={cancel}>{fields.cancel}</Button></div>
    </form>
  </>;
}
