import React, { useEffect, useId, useMemo, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Check, ChevronDown, Search } from 'lucide-react';

function normalizeSearchText(input: string): string {
  return input
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'd')
    .toLowerCase()
    .trim();
}

type ParsedItem =
  | { kind: 'group'; key: string; label: string }
  | { kind: 'option'; key: string; value: string; label: React.ReactNode; text: string; disabled: boolean };

function getNodeText(node: React.ReactNode): string {
  if (node == null || typeof node === 'boolean') return '';
  if (typeof node === 'string' || typeof node === 'number') return String(node);
  if (Array.isArray(node)) return node.map(getNodeText).join('');
  if (React.isValidElement(node)) {
    const props = node.props as { children?: React.ReactNode };
    return getNodeText(props.children);
  }
  return '';
}

function parseSelectChildren(children: React.ReactNode, prefix = 'opt'): ParsedItem[] {
  const items: ParsedItem[] = [];
  React.Children.toArray(children).forEach((child, idx) => {
    if (!React.isValidElement(child)) return;

    if (child.type === React.Fragment) {
      const props = child.props as { children?: React.ReactNode };
      items.push(...parseSelectChildren(props.children, `${prefix}-${idx}`));
      return;
    }

    if (typeof child.type === 'string' && child.type === 'optgroup') {
      const props = child.props as { label?: string; children?: React.ReactNode };
      if (props.label) {
        items.push({ kind: 'group', key: `${prefix}-grp-${idx}`, label: props.label });
      }
      items.push(...parseSelectChildren(props.children, `${prefix}-grp-${idx}`));
      return;
    }

    if (typeof child.type === 'string' && child.type === 'option') {
      const props = child.props as {
        value?: string | number | readonly string[];
        disabled?: boolean;
        children?: React.ReactNode;
      };
      const text = getNodeText(props.children).trim();
      const rawValue = props.value !== undefined ? String(props.value) : text;
      items.push({
        kind: 'option',
        key: child.key != null ? `${prefix}-${String(child.key)}` : `${prefix}-${idx}-${rawValue}`,
        value: rawValue,
        label: props.children,
        text: text || rawValue,
        disabled: Boolean(props.disabled),
      });
    }
  });
  return items;
}

export interface CustomSelectProps {
  id?: string;
  name?: string;
  value?: string | number | readonly string[];
  defaultValue?: string | number;
  onChange?: (e: React.ChangeEvent<HTMLSelectElement>) => void;
  disabled?: boolean;
  required?: boolean;
  className?: string;
  style?: React.CSSProperties;
  title?: string;
  'aria-label'?: string;
  'aria-labelledby'?: string;
  'data-testid'?: string;
  searchable?: boolean;
  searchPlaceholder?: string;
  children?: React.ReactNode;
}

/**
 * Memphis-styled accessible dropdown compatible with standard <select>/<option> JSX.
 * Renders the listbox via portal with width clamped to the trigger & viewport so it never
 * overflows on mobile screens or gets clipped inside overflow-hidden containers/modals.
 */
export function CustomSelect({
  id,
  name,
  value,
  defaultValue,
  onChange,
  disabled = false,
  required = false,
  className = 'select',
  style,
  title,
  'aria-label': ariaLabel,
  'aria-labelledby': ariaLabelledBy,
  'data-testid': dataTestId,
  searchable = false,
  searchPlaceholder = 'Tìm kiếm...',
  children,
}: CustomSelectProps) {
  const autoId = useId();
  const listboxId = `${id || autoId}-listbox`;
  const [open, setOpen] = useState(false);
  const [searchQuery, setSearchQuery] = useState('');
  const [uncontrolledVal, setUncontrolledVal] = useState<string>(
    defaultValue !== undefined ? String(defaultValue) : ''
  );
  const [menuPos, setMenuPos] = useState<{
    left: number;
    width: number;
    top?: number;
    bottom?: number;
    maxHeight: number;
  }>({ left: 0, width: 200, top: 0, maxHeight: 280 });

  const wrapperRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const listboxRef = useRef<HTMLDivElement>(null);
  const searchInputRef = useRef<HTMLInputElement>(null);

  const items = useMemo(() => parseSelectChildren(children), [children]);
  const options = useMemo(
    () => items.filter((item): item is Extract<ParsedItem, { kind: 'option' }> => item.kind === 'option'),
    [items]
  );

  const filteredItems = useMemo(() => {
    if (!searchable || !searchQuery.trim()) return items;
    const q = normalizeSearchText(searchQuery);
    return items.filter(
      (item) => item.kind === 'option' && normalizeSearchText(item.text).includes(q)
    );
  }, [items, searchable, searchQuery]);

  const currentValue =
    value !== undefined
      ? String(Array.isArray(value) ? value[0] ?? '' : value)
      : uncontrolledVal || (options[0]?.value ?? '');

  const selectedOption = options.find((o) => o.value === currentValue) ?? options[0] ?? null;

  // A combobox button takes no name from its content, so a dropdown with no label of its own (no aria-label,
  // aria-labelledby or <label for={id}>) is named by its tooltip, else by the option it shows (WCAG 4.1.2).
  let accessibleName = ariaLabel;
  const hasOwnLabel = ariaLabel !== undefined || ariaLabelledBy !== undefined || id !== undefined;
  if (!hasOwnLabel) {
    if (title) {
      accessibleName = title;
    } else if (selectedOption) {
      accessibleName = selectedOption.text;
    }
  }

  const updateMenuPosition = () => {
    const el = triggerRef.current;
    if (!el) return;
    const rect = el.getBoundingClientRect();
    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const minMenuWidth = Math.min(Math.max(rect.width, 150), vw - 16);
    const width = Math.min(Math.max(rect.width, minMenuWidth), vw - 16);
    const left = Math.max(8, Math.min(rect.left, vw - width - 8));
    const spaceBelow = vh - rect.bottom - 12;
    const spaceAbove = rect.top - 12;
    const openUpward = spaceBelow < 180 && spaceAbove > spaceBelow;

    if (openUpward) {
      setMenuPos({
        left,
        width,
        bottom: vh - rect.top + 6,
        maxHeight: Math.min(280, Math.max(120, spaceAbove)),
      });
    } else {
      setMenuPos({
        left,
        width,
        top: rect.bottom + 6,
        maxHeight: Math.min(280, Math.max(120, spaceBelow)),
      });
    }
  };

  useEffect(() => {
    if (!open) {
      setSearchQuery('');
      return;
    }
    updateMenuPosition();
    if (searchable) {
      window.setTimeout(() => searchInputRef.current?.focus(), 0);
    }

    const handlePointerDown = (e: MouseEvent) => {
      const target = e.target as Node;
      if (
        wrapperRef.current?.contains(target) ||
        listboxRef.current?.contains(target)
      ) {
        return;
      }
      setOpen(false);
    };
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setOpen(false);
        triggerRef.current?.focus();
      }
    };
    const handleReposition = () => updateMenuPosition();

    document.addEventListener('mousedown', handlePointerDown);
    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('resize', handleReposition);
    window.addEventListener('scroll', handleReposition, true);
    return () => {
      document.removeEventListener('mousedown', handlePointerDown);
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('resize', handleReposition);
      window.removeEventListener('scroll', handleReposition, true);
    };
  }, [open]);

  const handleSelectOption = (nextVal: string) => {
    setOpen(false);
    if (value === undefined) {
      setUncontrolledVal(nextVal);
    }
    if (nextVal !== currentValue && onChange) {
      const syntheticEvent = {
        target: { value: nextVal, name: name ?? '' },
        currentTarget: { value: nextVal, name: name ?? '' },
      } as unknown as React.ChangeEvent<HTMLSelectElement>;
      onChange(syntheticEvent);
    }
  };

  // Split layout vs button visual styles cleanly
  const {
    width,
    minWidth,
    maxWidth,
    flex,
    flexGrow,
    flexShrink,
    flexBasis,
    margin,
    marginTop,
    marginBottom,
    marginLeft,
    marginRight,
    alignSelf,
    ...triggerVisualStyle
  } = style ?? {};

  const isCompact =
    className.includes('input--sm') ||
    className.includes('select--sm') ||
    String(triggerVisualStyle.padding ?? '').startsWith('4px') ||
    String(triggerVisualStyle.padding ?? '').startsWith('5px') ||
    triggerVisualStyle.fontSize === 13;

  const isInputVariant = className.includes('input');

  const wrapperStyle: React.CSSProperties = {
    position: 'relative',
    display: width === 'auto' ? 'inline-block' : 'block',
    width: width ?? (flex ? undefined : '100%'),
    minWidth: minWidth ?? 0,
    maxWidth: maxWidth ?? '100%',
    flex,
    flexGrow,
    flexShrink,
    flexBasis,
    margin,
    marginTop,
    marginBottom,
    marginLeft,
    marginRight,
    alignSelf,
  };

  return (
    <div ref={wrapperRef} style={wrapperStyle}>
      {required && (
        <input
          tabIndex={-1}
          aria-hidden="true"
          required
          value={currentValue}
          onChange={() => {}}
          style={{
            position: 'absolute',
            inset: 0,
            opacity: 0,
            width: '100%',
            height: '100%',
            pointerEvents: 'none',
          }}
        />
      )}
      <button
        ref={triggerRef}
        id={id}
        type="button"
        role="combobox"
        aria-expanded={open}
        aria-haspopup="listbox"
        aria-controls={open ? listboxId : undefined}
        aria-label={accessibleName}
        aria-labelledby={ariaLabelledBy}
        data-testid={dataTestId}
        title={title}
        disabled={disabled}
        className={className}
        onClick={() => {
          if (!disabled) setOpen((prev) => !prev);
        }}
        style={{
          width: '100%',
          maxWidth: '100%',
          minWidth: 0,
          minHeight: isCompact ? 34 : 42,
          padding: isCompact ? '5px 10px' : '8px 14px',
          borderRadius: isInputVariant && !isCompact ? 'var(--radius-sm)' : 'var(--radius-full)',
          border: '2px solid var(--color-fg)',
          background: disabled ? 'var(--color-muted)' : 'var(--color-card)',
          color: 'var(--text-primary)',
          fontWeight: 700,
          fontSize: isCompact ? 'var(--type-helper)' : 'var(--type-helper)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 8,
          textAlign: 'left',
          cursor: disabled ? 'not-allowed' : 'pointer',
          boxShadow: open ? '3px 3px 0 0 var(--color-accent)' : '2px 2px 0 0 var(--color-fg)',
          transition: 'box-shadow 0.15s ease, border-color 0.15s ease',
          ...triggerVisualStyle,
          borderColor: open ? 'var(--color-accent)' : (triggerVisualStyle.borderColor ?? 'var(--color-fg)'),
        }}
      >
        <span
          style={{
            overflow: 'hidden',
            textOverflow: 'ellipsis',
            whiteSpace: 'nowrap',
            minWidth: 0,
            flex: 1,
          }}
        >
          {selectedOption ? selectedOption.label : '—'}
        </span>
        <ChevronDown
          size={isCompact ? 14 : 16}
          aria-hidden="true"
          style={{
            flexShrink: 0,
            transform: open ? 'rotate(180deg)' : 'none',
            transition: 'transform 0.15s ease',
          }}
        />
      </button>

      {open &&
        options.length > 0 &&
        createPortal(
          <div
            ref={listboxRef}
            id={listboxId}
            role="listbox"
            aria-label={ariaLabel}
            aria-labelledby={ariaLabelledBy}
            style={{
              position: 'fixed',
              left: menuPos.left,
              top: menuPos.top,
              bottom: menuPos.bottom,
              width: menuPos.width,
              maxWidth: 'calc(100vw - 16px)',
              maxHeight: menuPos.maxHeight,
              overflowY: 'auto',
              background: '#FFFFFF',
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-md)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
              padding: 4,
              zIndex: 2500,
              display: 'flex',
              flexDirection: 'column',
              gap: 2,
            }}
          >
            {searchable && (
              <div
                style={{
                  position: 'sticky',
                  top: -4,
                  background: '#FFFFFF',
                  padding: '4px 4px 6px',
                  borderBottom: '1px solid var(--color-border)',
                  marginBottom: 4,
                  zIndex: 1,
                }}
              >
                <div style={{ position: 'relative', display: 'flex', alignItems: 'center' }}>
                  <Search
                    size={14}
                    aria-hidden="true"
                    style={{ position: 'absolute', left: 10, color: 'var(--text-secondary)', pointerEvents: 'none' }}
                  />
                  <input
                    ref={searchInputRef}
                    type="text"
                    value={searchQuery}
                    onChange={(e) => setSearchQuery(e.target.value)}
                    onKeyDown={(e) => {
                      if (e.key === 'Escape') {
                        setOpen(false);
                        triggerRef.current?.focus();
                      }
                      e.stopPropagation();
                    }}
                    placeholder={searchPlaceholder}
                    aria-label={searchPlaceholder}
                    style={{
                      width: '100%',
                      padding: '6px 10px 6px 30px',
                      borderRadius: 'var(--radius-sm)',
                      border: '1.5px solid var(--color-fg)',
                      fontSize: 'var(--type-helper)',
                      fontWeight: 600,
                      outline: 'none',
                    }}
                  />
                </div>
              </div>
            )}
            {filteredItems.length === 0 ? (
              <div
                style={{
                  padding: '10px 12px',
                  fontSize: 'var(--type-helper)',
                  color: 'var(--text-secondary)',
                  textAlign: 'center',
                }}
              >
                Không tìm thấy kết quả phù hợp
              </div>
            ) : (
              filteredItems.map((item) => {
              if (item.kind === 'group') {
                return (
                  <div
                    key={item.key}
                    style={{
                      padding: '6px 10px 4px',
                      fontSize: 'var(--type-helper)',
                      fontWeight: 800,
                      textTransform: 'uppercase',
                      letterSpacing: '0.04em',
                      color: 'var(--text-secondary)',
                    }}
                  >
                    {item.label}
                  </div>
                );
              }
              const isSelected = item.value === currentValue;
              return (
                <button
                  key={item.key}
                  type="button"
                  role="option"
                  aria-selected={isSelected}
                  disabled={item.disabled}
                  onClick={() => handleSelectOption(item.value)}
                  style={{
                    width: '100%',
                    textAlign: 'left',
                    padding: '8px 12px',
                    borderRadius: 'var(--radius-sm)',
                    border: isSelected ? '1.5px solid var(--color-fg)' : '1.5px solid transparent',
                    background: isSelected ? 'var(--color-accent-soft)' : 'transparent',
                    color: item.disabled
                      ? 'var(--text-secondary)'
                      : isSelected
                        ? 'var(--color-accent)'
                        : 'var(--color-fg)',
                    fontWeight: isSelected ? 800 : 600,
                    fontSize: 'var(--type-helper)',
                    lineHeight: 1.35,
                    whiteSpace: 'normal',
                    wordBreak: 'break-word',
                    cursor: item.disabled ? 'not-allowed' : 'pointer',
                    opacity: item.disabled ? 0.55 : 1,
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: 8,
                  }}
                >
                  <span style={{ flex: 1, minWidth: 0 }}>{item.label}</span>
                  {isSelected && <Check size={14} aria-hidden="true" style={{ flexShrink: 0 }} />}
                </button>
              );
            })
            )}
          </div>,
          document.body
        )}
    </div>
  );
}
