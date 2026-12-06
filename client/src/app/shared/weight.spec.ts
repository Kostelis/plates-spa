import { formatRecord, formatWeight } from './weight';

describe('formatWeight', () => {
  it.each([
    [60, '60 kg'],
    [47.5, '47,5 kg'],
    [42.5, '42,5 kg'],
    [500, '500 kg'],
    [0, '0 kg'],
  ])('prints %d as „%s“', (kg, text) => {
    expect(formatWeight(kg)).toBe(text);
  });
});

describe('formatRecord', () => {
  it.each([
    [76, '76,0 kg'],
    [74, '74,0 kg'],
    [58.6, '58,6 kg'],
  ])('prints %d with one decimal as „%s“', (kg, text) => {
    expect(formatRecord(kg)).toBe(text);
  });
});
