import { DecisionCode } from '../api/plates-api';

// The client's one place that knows the decision codes (glossary labels). The reason text always comes from the API.
const labels: Record<DecisionCode, string> = {
  [DecisionCode.Increase]: 'DIDINTI',
  [DecisionCode.Limit]: 'RIBA',
  [DecisionCode.Hold]: 'IŠLAIKYTI',
  [DecisionCode.Failure]: 'NESĖKMĖ',
  [DecisionCode.Deload]: 'MAŽINTI',
};

export function decisionLabel(code: DecisionCode): string {
  return labels[code];
}
