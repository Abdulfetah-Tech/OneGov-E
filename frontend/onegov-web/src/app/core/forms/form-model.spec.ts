import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import {
  FormDefinition,
  FormField,
  buildPayload,
  fieldErrorsFrom,
  fieldValues,
  isMissing,
  isRequired,
  localized,
  sameValues,
} from './form-model';

const text = (en: string, am = '', om = '') => ({ en, am, om });

function field(overrides: Partial<FormField> & { key: string }): FormField {
  return {
    type: 'text',
    label: text(overrides.key),
    hint: null,
    required: false,
    maxLength: 200,
    pattern: null,
    min: null,
    max: null,
    mustBeInPast: false,
    options: null,
    requiredWhen: null,
    ...overrides,
  };
}

const FORM: FormDefinition = {
  serviceCode: 'X',
  version: 1,
  fields: [
    field({ key: 'name', required: true }),
    field({ key: 'income', type: 'number' }),
    field({ key: 'abroad', type: 'boolean' }),
    field({ key: 'reason', type: 'choice' }),
    field({ key: 'details', requiredWhen: { fieldKey: 'reason', equalsValue: 'other' } }),
  ],
};

describe('localized', () => {
  it('uses the reader\'s language and falls back to English when a translation is empty', () => {
    const label = text('Name', 'ስም', '');

    expect(localized(label, 'en')).toBe('Name');
    expect(localized(label, 'am')).toBe('ስም');
    expect(localized(label, 'om')).toBe('Name');
  });
});

describe('isMissing', () => {
  it('treats empty and blank text, null and undefined as missing but not zero or false', () => {
    for (const value of [undefined, null, '', '   ']) {
      expect(isMissing(value)).toBe(true);
    }
    for (const value of [0, false, 'x']) {
      expect(isMissing(value)).toBe(false);
    }
  });
});

describe('isRequired', () => {
  it('is always true for required fields and follows the condition for conditional ones', () => {
    const conditional = FORM.fields[4]!;

    expect(isRequired(FORM.fields[0]!, {})).toBe(true);
    expect(isRequired(conditional, {})).toBe(false);
    expect(isRequired(conditional, { reason: 'lost' })).toBe(false);
    expect(isRequired(conditional, { reason: 'other' })).toBe(true);
  });
});

describe('buildPayload', () => {
  it('keeps only the form\'s fields, trims text and leaves out empty values', () => {
    const payload = buildPayload(FORM, { name: '  Abebe ', income: 1200, abroad: false, reason: '', stray: 'x' });

    expect(payload).toEqual({ name: 'Abebe', income: 1200, abroad: false });
  });

  it('drops numbers that are not finite', () => {
    expect(buildPayload(FORM, { income: Number.NaN })).toEqual({});
  });
});

describe('fieldValues and sameValues', () => {
  it('picks the form\'s own values out of a saved payload', () => {
    expect(fieldValues(FORM, { name: 'A', other: 1, income: 5 })).toEqual({ name: 'A', income: 5 });
  });

  it('ignores order, empty entries and surrounding spaces when comparing', () => {
    expect(sameValues({ a: '1', b: '' }, { a: ' 1 ' })).toBe(true);
    expect(sameValues({ a: '1', b: 2 }, { b: 2, a: '1' })).toBe(true);
    expect(sameValues({ a: '1' }, { a: '2' })).toBe(false);
    expect(sameValues({ a: false }, {})).toBe(false);
  });
});

describe('fieldErrorsFrom', () => {
  it('reads the field problems out of a refused request', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { type: 'application.invalid_payload', errors: { tin: 'pattern', employmentIncome: 'required' } },
    });

    expect(fieldErrorsFrom(error)).toEqual({ tin: 'pattern', employmentIncome: 'required' });
  });

  it('is empty when there are none', () => {
    expect(fieldErrorsFrom(new HttpErrorResponse({ status: 400, error: { type: 'x' } }))).toEqual({});
    expect(fieldErrorsFrom(new Error('x'))).toEqual({});
  });
});
