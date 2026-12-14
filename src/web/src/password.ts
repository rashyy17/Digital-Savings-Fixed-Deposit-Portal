// Mirrors PasswordPolicy.cs on the server. The server is the real check; this is for feedback while typing.

export type PasswordRule = { label: string; test: (password: string) => boolean };

export const passwordRules: PasswordRule[] = [
  { label: '12 to 256 characters', test: (p) => p.length >= 12 && p.length <= 256 },
  { label: 'An uppercase letter', test: (p) => /\p{Lu}/u.test(p) },
  { label: 'A lowercase letter', test: (p) => /\p{Ll}/u.test(p) },
  { label: 'A number', test: (p) => /\p{Nd}/u.test(p) },
  { label: 'A special character (e.g. ! @ # $ -)', test: (p) => /[^\p{L}\p{Nd}]/u.test(p) },
];

export const isStrongPassword = (password: string) =>
  passwordRules.every((rule) => rule.test(password));
