import { createContext, useCallback, useContext, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { ConfirmDialog } from '../components/common/ConfirmDialog';

/** What the shared confirmation dialog shows. Texts come from the SRS messages where one exists (MSG45, MSG65, …). */
export interface ConfirmOptions {
  title: string;
  /** Text (line breaks kept) or any content, e.g. a list of the rows left out */
  body: ReactNode;
  confirmText?: string;
  cancelText?: string;
}

type ConfirmFn = (options: ConfirmOptions) => Promise<boolean>;

const ConfirmContext = createContext<ConfirmFn | null>(null);

/**
 * One confirmation dialog for the whole app, in place of the browser's window.confirm: styled like the app, can show
 * lists, and Escape or "Hủy" answers false. Mounted once around the routes (App.tsx).
 */
export function ConfirmProvider({ children }: { children: ReactNode }) {
  const [options, setOptions] = useState<ConfirmOptions | null>(null);
  const resolveRef = useRef<((value: boolean) => void) | null>(null);

  const confirm = useCallback<ConfirmFn>(
    (next) =>
      new Promise<boolean>((resolve) => {
        // A second request while one is open answers the first with "no"
        resolveRef.current?.(false);
        resolveRef.current = resolve;
        setOptions(next);
      }),
    [],
  );

  const answer = (value: boolean) => {
    resolveRef.current?.(value);
    resolveRef.current = null;
    setOptions(null);
  };

  return (
    <ConfirmContext.Provider value={confirm}>
      {children}
      <ConfirmDialog
        open={options !== null}
        title={options?.title ?? ''}
        confirmText={options?.confirmText}
        cancelText={options?.cancelText}
        onConfirm={() => answer(true)}
        onCancel={() => answer(false)}
      >
        {options?.body}
      </ConfirmDialog>
    </ConfirmContext.Provider>
  );
}

/** `const confirm = useConfirm(); if (!(await confirm({ title, body }))) return;` */
// eslint-disable-next-line react-refresh/only-export-components
export function useConfirm(): ConfirmFn {
  const confirm = useContext(ConfirmContext);
  if (!confirm) throw new Error('useConfirm must be used inside <ConfirmProvider> (App.tsx).');
  return confirm;
}
