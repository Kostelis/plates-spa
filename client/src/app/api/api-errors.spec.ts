import { ApiException } from './plates-api';
import { toPageError } from './api-errors';

const unreachable = 'Nepavyko susisiekti su serveriu. Bandykite dar kartą.';

function apiException(status: number, body: unknown): ApiException {
  const text = typeof body === 'string' ? body : JSON.stringify(body);
  return new ApiException('', status, text, {}, null);
}

describe('toPageError', () => {
  it('returns the errors of a 400, in both shapes the API sends', () => {
    const errors = [
      {
        exerciseId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0b11',
        setNumber: 2,
        message: '2-osios serijos svoris 1000 kg viršija 500 kg ribą',
      },
      { exerciseIndex: 1, exerciseId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0b12', message: 'Pratime neatlikta nė viena serija' },
    ];

    expect(toPageError(apiException(400, { status: 400, errors }))).toEqual({ errors });
  });

  it('returns the field errors of a 400 with errors keyed by field', () => {
    const errors = {
      name: ['Įveskite vardą'],
      password: ['Slaptažodis per trumpas', 'Slaptažodyje turi būti skaičius'],
    };

    expect(
      toPageError(apiException(400, { title: 'One or more validation errors occurred.', status: 400, errors })),
    ).toEqual({ fieldErrors: errors });
  });

  it('keeps the detail next to the field errors, for pages that show only a message', () => {
    const errors = { plan: ['Pasirinkite planą'] };

    expect(toPageError(apiException(400, { status: 400, detail: 'Neteisingi duomenys', errors }))).toEqual({
      fieldErrors: errors,
      message: 'Neteisingi duomenys',
    });
  });

  it('returns the detail of a 400 whose errors are keyed by field but empty', () => {
    expect(toPageError(apiException(400, { status: 400, detail: 'Pasirinkite planą', errors: {} }))).toEqual({
      message: 'Pasirinkite planą',
    });
  });

  it.each([
    [400, 'Jums nepriskirta programa'],
    [401, 'Neteisingas el. paštas arba slaptažodis'],
    [404, 'Klientas nerastas'],
    [409, 'Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.'],
  ])('returns the detail of a %i', (status, detail) => {
    expect(toPageError(apiException(status, { status, detail }))).toEqual({ message: detail });
  });

  it.each([
    ['a lost connection (status 0)', apiException(0, '')],
    ['a server error', apiException(500, { status: 500, detail: 'Internal' })],
    ['a 400 that is not a problem', apiException(400, 'not json')],
    ['a 404 without a detail', apiException(404, '')],
    ['something that is not an ApiException', new Error('boom')],
  ])('says the server cannot be reached for %s', (_, error) => {
    expect(toPageError(error)).toEqual({ message: unreachable });
  });
});
