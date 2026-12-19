import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';

interface PrintSheetProps {
  children: ReactNode;
}

/**
 * A document that the page prints instead of the screen (e.g. the class roster with every student, not only the shown
 * page of the table). It is placed straight under <body>, hidden on screen, and is the only thing the browser prints
 * while it exists (styles/components.css, "PRINT STYLES"). Render at most one per page.
 */
export function PrintSheet({ children }: PrintSheetProps) {
  return createPortal(<div className="print-sheet">{children}</div>, document.body);
}
