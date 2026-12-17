# Writing rules

- Start with what the reader needs to do. Leave background for later, or leave it out.
- Put the goal before the action: "To add a module, copy the folder", not "Copy the folder to add a module".
- Use verbs: "The service creates the report", not "The creation of the report is performed".
- Address the reader as "you". Do not assume anyone's gender.
- Explain a term or acronym the first time: "Architecture Decision Record (ADR)".
- Use one name for each thing, the same one the code uses.
- Headings say what the section answers, and follow a logical hierarchy with a single H1.
- Use a numbered list for steps, a table to compare or look up, and prose for the reasons.
- Put a warning before the step that can lose data, not after it.
- Write placeholders in an obvious way, such as `<name>`. Never use real credentials, customers or addresses.

| Avoid | Write |
|---|---|
| "Recently we changed X to Y" | How Y works. History belongs to Git |
| "Simply run..." | "Run..." |
| A copy of the code in prose | Why the code is like that, or nothing |
| "TODO: document" | The documentation, or an issue |
