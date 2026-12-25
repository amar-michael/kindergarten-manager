import { formLines } from './form-text';

describe('formLines', () => {
  it('reads headings, text and empty lines', () => {
    expect(formLines('# פרטי הילד\nשם: נועם\n\nסוף')).toEqual([
      { kind: 'heading', text: 'פרטי הילד' },
      { kind: 'text', text: 'שם: נועם' },
      { kind: 'gap', text: '' },
      { kind: 'text', text: 'סוף' },
    ]);
  });

  it('keeps HTML as plain text', () => {
    expect(formLines('<b>x</b>')[0]).toEqual({ kind: 'text', text: '<b>x</b>' });
  });
});
