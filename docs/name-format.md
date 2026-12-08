# People's names – why SAWP does not auto-format them

Status: **team guidance** (07/12/2026); the accepted name format is **decided** (08/12/2026, OVR-16 in
[srs-overrides.md](srs-overrides.md)); only letter case is still open (see [Still to decide](#still-to-decide)). Names
are stored as typed, with only leading and trailing spaces removed. Related: [import-spec.md](import-spec.md) (IMP-G01,
IMP-S04, IMP-S20, decision D7).

> **For team members and AI coding agents:** do not add code that changes a name the user typed – no upper-casing,
> no "Title Case", no collapsing spaces, no moving tone marks – in a form, an import, an API or the database. If a
> name is wrong, report it to the user with the reason and let them correct it. Changing how a name is *shown* (e.g.
> in capitals on a printed list) is fine, as long as the stored value stays as typed.

## What SAWP does today

- **Stored as typed.** A name (student, guardian, staff) is stored as typed, trimmed only – in the composed Unicode
  form (see below).
- **Checked, never fixed.** A name has at least 2 words (family name and given name) of Vietnamese letters, single
  spaces between them, at most 100 characters (OVR-16, `StudentValidationHelper.ValidateFullName`). A name that fails
  is refused with the reason, never changed to pass. Apostrophes, hyphens, foreign letters and one-word names are out
  of scope (OVR-16 lists them).
- **No conversion except the Unicode form.** Nothing converts the letter case or the tone-mark placement. Names and
  addresses are converted once to the composed Unicode form (NFC) where they enter SAWP – the `[VietnameseText]` DTO
  properties and the importers' name and address cells – which never changes how they look (OVR-16). Every other
  field (codes, emails, phones, passwords) is read exactly as typed.

## Why not convert names automatically

1. **A name is a legal fact, not free text.**
   - Official records copy the name exactly as written on the birth certificate (giấy khai sinh), including details
     such as where the tone mark sits ("Hoà" or "Hòa", "Thuý" or "Thúy"). Both spellings are in use, and the
     certificate fixes one of them.
   - A program that "corrects" the spelling stores a name that is not the child's legal name. The school then finds
     the difference only when a certificate or report is checked against the birth certificate.
2. **Silent changes hide mistakes.**
   - At the demo, an edited value was accepted and nobody saw it. Automatic formatting has the same effect: the user
     typed one thing, SAWP stored another, and nothing says so.
   - A value that is wrong should be refused with the reason, so the person who has the source document fixes it.
3. **Capitals lose information.**
   - Some official documents print names in capitals (e.g. the cover of the record book, ID cards). That is a way of
     **printing**, not of keeping, the name.
   - From capitals back to normal case, every word must be guessed. The guess is wrong for any name that is not a
     regular Vietnamese name, e.g. children of foreign parents, whom the school charter explicitly allows.
   - The other way, normal case to capitals, never loses anything.
4. **One value, many uses.**
   - The same name appears on screens, in notifications to parents, in exports and in audit entries.
   - If the stored value is the one the user typed and checked, every use shows the same name, and the audit log
     shows what really changed.
5. **Formatting rules differ by output.**
   - Capitals on a printed list, normal case on screen, given name first when sorting a class list, without accents
     when searching.
   - None of these is "the" name. Each is derived from the one stored value when it is needed.

## What to do instead

| Need | Do | Do not |
|---|---|---|
| A name typed in lower case or with double spaces | Refuse it with the reason ("viết hoa chữ cái đầu mỗi từ", "không được có nhiều khoảng trắng liền nhau") – once the format rule is decided | Fix it silently |
| A document that needs capitals | Convert to capitals **when printing or exporting** (`ToUpperInvariant()` is correct for every Vietnamese letter) | Store the capitals |
| Finding the same person spelled differently ("Hoà" / "Hòa", decomposed Unicode) | Compare with a **comparison key**: Unicode NFC, lower case, single spaces, tone placement made uniform | Rewrite either stored name |
| Searching without accents ("nguyen" → "Nguyễn") | Search on an accent-free key | Store names without accents |
| Sorting a class list | Sort by a **sort key**: given name (last word) first, Vietnamese alphabetical order (a ă â b c d đ e ê …) | Sort by the full name string, or by the database's default collation |

The keys are computed from the stored value. They can be stored in extra columns for speed, but they are never shown
as the name and never replace it.

**Shared helpers to build** (one module, used by the forms, the imports and the frontend, with unit tests):

| Helper | Returns |
|---|---|
| `ToOfficialName(name)` | The name in capitals |
| `NameKey(name)` | The comparison key |
| `NameSearchKey(name)` | The key without accents |
| `NameSortKey(name)` | The sort key |

Tests: đ/Đ, every vowel with every tone, decomposed input, old and new tone placement, one-word names, 100-character
names.

## Still to decide

- **Letter case** (import spec D7): must every word start with a capital, and is a name that only needs its letter
  case changed refused or offered a one-click correction that the user sees and confirms? Until decided, any case is
  accepted.
- Decided 08/12 (OVR-16): the characters allowed, the length, the two-word minimum; foreign names, apostrophes and
  hyphens are out of scope; names and addresses are converted to NFC where they enter (no other field), and database
  searches treat both Unicode forms as equal anyway.
