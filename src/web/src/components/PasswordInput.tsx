import { useState, type ComponentProps } from 'react';

type Props = Omit<ComponentProps<'input'>, 'type'>;

/**
 * A password box with a Show/Hide button, so the user can check what they typed.
 * Takes the same props as a normal <input>; only the type is controlled here.
 */
export default function PasswordInput(props: Props) {
  const [visible, setVisible] = useState(false);

  return (
    <div className="password-field">
      <input {...props} type={visible ? 'text' : 'password'} />
      <button
        type="button"
        className="toggle"
        aria-label={visible ? 'Hide password' : 'Show password'}
        aria-pressed={visible}
        onClick={() => setVisible(!visible)}
      >
        {visible ? 'Hide' : 'Show'}
      </button>
    </div>
  );
}
