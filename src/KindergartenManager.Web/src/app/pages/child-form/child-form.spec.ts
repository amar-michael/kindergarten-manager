import { isValidNationalId } from './child-form';

// The same cases as NationalIdTests.cs on the server, so both sides agree.
describe('isValidNationalId', () => {
  it.each(['000000018', '18', ' 000000026 ', '', null])('accepts %j', (id) => {
    expect(isValidNationalId(id)).toBe(true);
  });

  it.each(['000000019', '1234567890', '00000001a'])('rejects %j', (id) => {
    expect(isValidNationalId(id)).toBe(false);
  });
});
