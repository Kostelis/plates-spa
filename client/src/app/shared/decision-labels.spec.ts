import { DecisionCode } from '../api/plates-api';
import { decisionLabel } from './decision-labels';

describe('decisionLabel', () => {
  it.each([
    [DecisionCode.Increase, 'DIDINTI'],
    [DecisionCode.Limit, 'RIBA'],
    [DecisionCode.Hold, 'IŠLAIKYTI'],
    [DecisionCode.Failure, 'NESĖKMĖ'],
    [DecisionCode.Deload, 'MAŽINTI'],
  ])('labels %s as %s', (code, label) => {
    expect(decisionLabel(code)).toBe(label);
  });
});
