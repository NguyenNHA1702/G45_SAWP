// Tells a click that only ends a text selection apart from a real click.
//
// A click handler on a box or a group header also runs when the user drags over its text to copy it. Such a handler
// checks isTextSelected() first and does nothing when text is selected: a plain click clears the selection on mouse
// down, so it still works.

/** True when the user has selected some text on the page (a selection that is not just a caret). */
export function isTextSelected(): boolean {
  const selection = window.getSelection();
  if (selection === null) {
    return false;
  }
  return !selection.isCollapsed && selection.toString().length > 0;
}

/** "1 row", "300 rows": a count of file rows in the import screens. */
export function rowCountText(count: number): string {
  if (count === 1) {
    return '1 row';
  }
  return `${count} rows`;
}
