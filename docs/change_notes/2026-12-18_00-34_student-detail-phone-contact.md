# Student detail: phone numbers use the shared PhoneContact

## Problem

The student detail (Office Staff's student page, the Parent's "Hồ sơ & Lịch sử", the Teacher's roster "Chi tiết")
showed phone numbers with the older `ContactActions` pills: small (about 20 px high), with fixed pastel colours and a
"Chép" label. The leave quick view and the contact notes already used `PhoneContact`, the component meant for every
screen that shows a guardian's number: the number calls, an icon copies, Zalo opens a chat, each a 44 px touch target
with labels for screen readers.

## Requirement

Use the shared component on the student detail and check that nothing breaks (`docs/ui-guidelines.md`: touch targets,
no sideways scroll at 360 and 320 px).

## What changed

- `components/students/StudentGuardiansSection.tsx`: each guardian's phone uses `PhoneContact`, labelled with the
  guardian's name.
- `components/students/StudentDetailModal.tsx`: the homeroom teacher's and the primary guardian's phone use
  `PhoneContact`.
- The buttons are larger than the old pills. They wrap inside their card: at 320 px "Zalo" moves to a second line.

## How it was tested

New spec `tests/system/specs/42_phone_contact.spec.ts`: as Office Staff at 1024 px (HS001's student page), the Parent at
360 and 320 px and the Teacher at 360 px, every call, copy and Zalo button stays inside its card, and nothing scrolls
sideways. All 4 tests pass on a copy of the demo database; screenshots were checked.

## Left open

- `ContactActions` is still used on the Teacher roster rows, the Parent's child dashboard and attendance pages, and the
  attendance detail. Moving them to `PhoneContact` too would leave one component; not done here.
