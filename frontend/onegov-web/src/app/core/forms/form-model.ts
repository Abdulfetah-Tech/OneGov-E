import { HttpErrorResponse } from '@angular/common/http';

export type FieldType = 'text' | 'longtext' | 'number' | 'date' | 'choice' | 'boolean';

export interface LocalizedText {
  en: string;
  am: string;
  om: string;
}

export interface FormOption {
  value: string;
  label: LocalizedText;
}

export interface FormCondition {
  fieldKey: string;
  equalsValue: string;
}

export interface FormField {
  key: string;
  type: FieldType;
  label: LocalizedText;
  hint: LocalizedText | null;
  required: boolean;
  maxLength: number;
  pattern: string | null;
  min: number | null;
  max: number | null;
  mustBeInPast: boolean;
  options: FormOption[] | null;
  requiredWhen: FormCondition | null;
}

export interface FormDefinition {
  serviceCode: string;
  version: number;
  fields: FormField[];
}

export type FormValues = Record<string, unknown>;

/** Text in the reader's language, falling back to English when the translation is empty. */
export function localized(text: LocalizedText, lang: string): string {
  const value = lang === 'am' ? text.am : lang === 'om' ? text.om : text.en;
  return value?.trim() ? value : text.en;
}

export function isMissing(value: unknown): boolean {
  return value === undefined || value === null || (typeof value === 'string' && value.trim() === '');
}

/** Whether a field must be filled right now: always for required fields, or when another field has a particular answer. */
export function isRequired(field: FormField, values: FormValues): boolean {
  if (field.required) {
    return true;
  }
  const condition = field.requiredWhen;
  return condition !== null && values[condition.fieldKey] === condition.equalsValue;
}

/** What to send to the server: only the form's own fields, with empty ones left out and text trimmed. */
export function buildPayload(form: FormDefinition, values: FormValues): Record<string, unknown> {
  const payload: Record<string, unknown> = {};
  for (const field of form.fields) {
    const value = values[field.key];
    if (isMissing(value)) {
      continue;
    }
    if (typeof value === 'string') {
      payload[field.key] = value.trim();
    } else if (typeof value === 'number') {
      if (Number.isFinite(value)) {
        payload[field.key] = value;
      }
    } else if (typeof value === 'boolean') {
      payload[field.key] = value;
    }
  }
  return payload;
}

/** The part of a saved payload that belongs to the form. */
export function fieldValues(form: FormDefinition, payload: Record<string, unknown>): FormValues {
  const values: FormValues = {};
  for (const field of form.fields) {
    if (!isMissing(payload[field.key])) {
      values[field.key] = payload[field.key];
    }
  }
  return values;
}

/** True when two sets of values mean the same thing: order and empty entries do not matter. */
export function sameValues(a: FormValues, b: FormValues): boolean {
  const canonical = (values: FormValues): string =>
    JSON.stringify(
      Object.keys(values)
        .filter((key) => !isMissing(values[key]))
        .sort()
        .map((key) => [key, typeof values[key] === 'string' ? (values[key] as string).trim() : values[key]]),
    );
  return canonical(a) === canonical(b);
}

/** The per-field problems the API names in a refused request, as field key to reason code. */
export function fieldErrorsFrom(error: unknown): Record<string, string> {
  if (!(error instanceof HttpErrorResponse)) {
    return {};
  }
  const errors: unknown = error.error?.errors;
  if (typeof errors !== 'object' || errors === null) {
    return {};
  }
  const result: Record<string, string> = {};
  for (const [key, value] of Object.entries(errors)) {
    if (typeof value === 'string') {
      result[key] = value;
    }
  }
  return result;
}
