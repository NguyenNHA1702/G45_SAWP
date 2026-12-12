# Unit test report: sheet names for methods with a simple name

The unit test report (Excel) has one sheet per tested method, named after the method in lower camel case without
`Async` (for example `LoginAsync` -> `login`). A few methods have a name that says too little on its own, so their
sheet name starts with the class name. Every other method keeps its plain name, and the names that already existed
in the team's report are unchanged.

| Class | Method | Sheet name | Why |
| --- | --- | --- | --- |
| `AccountLinkService` | `IssueAsync` | `issueAccountLink` | "issue" does not say what is issued |
| `EmailAddressRules` | `IsValid` | `emailAddressIsValid` | "IsValid" does not say what is validated |
| `EmailTemplateRenderer` | `Render` | `emailTemplateRender` | "Render" does not say what is rendered |
| `UnicodeText` | `Nfc` | `unicodeNfc` | "Nfc" is only a normalisation form name |
| `LunchMenu` | `GetDishesAsync` | `lunchMenuGetDishes` | "getDishes" does not say whose dishes |
| `ClassImporter` | `PreviewAsync` | `classImporterPreview` | `StaffImporter` has the same method name |
| `ClassImporter` | `ImportAsync` | `classImporterImport` | `StaffImporter` has the same method name |
| `StaffImporter` | `PreviewAsync` | `staffImporterPreview` | same method name as `ClassImporter` |
| `StaffImporter` | `ImportAsync` | `staffImporterImport` | same method name as `ClassImporter` |
| `ParentScope` | `ManagedBy` | `parentScopeManagedBy` | the class is a set of parent-visibility rules, not a service |
| `ParentScope` | `Manages` | `parentScopeManages` | same |

Rules for a new method:

- Use the plain method name unless it is a single generic verb, has no domain word in it, or is the same as a method
  of another class.
- In that case add the class name in front: `<className><MethodName>`.
- An Excel sheet name has at most 31 characters, so keep the class and method names short.
