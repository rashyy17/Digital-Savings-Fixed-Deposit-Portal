import { passwordRules } from '../password';

/** Live checklist of the password rules for the text typed so far. */
export default function PasswordRules({ password }: { password: string }) {
  return (
    <ul className="rules" aria-label="Password requirements">
      {passwordRules.map((rule) => {
        const met = rule.test(password);
        return (
          <li key={rule.label} className={met ? 'met' : ''}>
            {met ? '✓' : '○'} {rule.label}
          </li>
        );
      })}
    </ul>
  );
}
