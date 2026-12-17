// Reads the texts a user may see from TypeScript files (.ts, .tsx), using the TypeScript compiler's syntax tree.
//
// Input: one file path per line on standard input (tools/check_user_text_ids.py chooses the files).
// Output: one JSON object per line on standard output: {"file": path, "line": number, "text": text}.
// The Python script then looks for requirement ids in these texts; this program only finds the texts.
//
// What is a text:
//   - a string literal: "…", '…';
//   - a template literal: `…`, with each filled-in part ${…} written as "{…}";
//   - the on-screen text between JSX tags, e.g. <p>Lưu lại</p>.
// What is not a text:
//   - comments (the syntax tree keeps them apart from the code, so they never show up here);
//   - module names of import and export lines, e.g. import x from "react";
//   - string types, e.g. type Mode = "new" | "update";
//   - literals inside a console call, e.g. console.error("…") (the browser console, like the server log);
//   - in constants/messages.ts, everything except the "content" of each message.
//
// The TypeScript compiler comes from the web client's own packages (sawp-frontend/node_modules).

const fs = require("fs");
const path = require("path");
const readline = require("readline");

const ts = require(path.join(__dirname, "..", "sawp-frontend", "node_modules", "typescript"));

// The file whose messages are read only by their "content" property.
const MESSAGES_FILE_NAME = "messages.ts";

// The property that holds a message's text in messages.ts.
const MESSAGE_TEXT_PROPERTY = "content";

// What replaces a filled-in part of a template literal, so the Python script skips it as a placeholder.
const FILLED_IN_PART_MARK = "{…}";

function writeText(file, sourceFile, node, text) {
  const position = sourceFile.getLineAndCharacterOfPosition(node.getStart(sourceFile));
  const record = { file: file, line: position.line + 1, text: text };
  process.stdout.write(JSON.stringify(record) + "\n");
}

function textOfTemplate(template) {
  let text = template.head.text;
  for (const span of template.templateSpans) {
    text = text + FILLED_IN_PART_MARK + span.literal.text;
  }
  return text;
}

function isModuleName(node) {
  const parent = node.parent;
  if (parent === undefined) {
    return false;
  }
  if (ts.isImportDeclaration(parent) || ts.isExportDeclaration(parent)) {
    return parent.moduleSpecifier === node;
  }
  if (ts.isExternalModuleReference(parent)) {
    return true;
  }
  // import("./page") and require("x")
  if (ts.isCallExpression(parent) && parent.arguments.includes(node)) {
    const callee = parent.expression;
    if (callee.kind === ts.SyntaxKind.ImportKeyword) {
      return true;
    }
    if (ts.isIdentifier(callee) && callee.text === "require") {
      return true;
    }
  }
  return false;
}

function isStringType(node) {
  return node.parent !== undefined && ts.isLiteralTypeNode(node.parent);
}

function isInsideConsoleCall(node) {
  let current = node.parent;
  while (current !== undefined) {
    if (ts.isCallExpression(current) && ts.isPropertyAccessExpression(current.expression)) {
      const target = current.expression.expression;
      if (ts.isIdentifier(target) && target.text === "console") {
        return true;
      }
    }
    current = current.parent;
  }
  return false;
}

function isMessageText(node) {
  const parent = node.parent;
  if (parent === undefined || !ts.isPropertyAssignment(parent)) {
    return false;
  }
  if (parent.initializer !== node) {
    return false;
  }
  const name = parent.name;
  return (ts.isIdentifier(name) || ts.isStringLiteral(name)) && name.text === MESSAGE_TEXT_PROPERTY;
}

function readFile(file) {
  const source = fs.readFileSync(file, "utf8");
  const scriptKind = file.endsWith(".tsx") ? ts.ScriptKind.TSX : ts.ScriptKind.TS;
  const sourceFile = ts.createSourceFile(file, source, ts.ScriptTarget.Latest, true, scriptKind);
  const isMessagesFile = path.basename(file) === MESSAGES_FILE_NAME;

  function visit(node) {
    let text = null;

    if (ts.isStringLiteral(node) || ts.isNoSubstitutionTemplateLiteral(node)) {
      text = node.text;
    } else if (ts.isTemplateExpression(node)) {
      text = textOfTemplate(node);
    } else if (ts.isJsxText(node)) {
      const trimmed = node.text.trim();
      if (trimmed.length > 0) {
        text = trimmed;
      }
    }

    let skip = text === null;
    if (!skip && (isModuleName(node) || isStringType(node) || isInsideConsoleCall(node))) {
      skip = true;
    }
    if (!skip && isMessagesFile && !isMessageText(node)) {
      skip = true;
    }
    if (!skip) {
      writeText(file, sourceFile, node, text);
    }

    // A template's parts are read with the whole template above, so its children are not visited again.
    // Its filled-in parts may hold literals of their own, which are visited through the spans' expressions.
    if (ts.isTemplateExpression(node)) {
      for (const span of node.templateSpans) {
        visit(span.expression);
      }
      return;
    }
    ts.forEachChild(node, visit);
  }

  visit(sourceFile);
}

const input = readline.createInterface({ input: process.stdin });
input.on("line", (line) => {
  if (line.length > 0) {
    readFile(line);
  }
});
