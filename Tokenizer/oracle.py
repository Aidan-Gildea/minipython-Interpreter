"""Oracle for the Mini-Python subset: prints CPython's own tokens and AST, and a parse tree (CST), in the course's format.

usage: python oracle.py tokens FILE            Python's tokens, one on each line
       python oracle.py ast [--pretty] FILE    Python's tree (AST), one line per top-level statement
       python oracle.py cst [--pretty] FILE    the parse tree (CST), one line per top-level statement
       python oracle.py cst --collapsed FILE   the parse tree as an outline, with each long chain of rules on one line
       python oracle.py fmt [FILE]             indents any S-expressions, such as your own parser's output
--pretty prints the same tree indented, for reading. Modes and flags are in small letters.
--collapsed shows a chain of rules with one part each by its first rule, its last, and how many levels down that is.
AST is short for abstract syntax tree, and CST is short for concrete syntax tree.
fmt is short for format: it makes a tree easy to read. Only the spaces and line breaks change.

A program that Python refuses prints SYNTAX ERROR. For Python that is not Mini-Python, ast and cst print UNSUPPORTED
and the reason; tokens does not check the language. It does not check that parentheses match either: a parser does."""
import ast, io, keyword, re, sys, token, tokenize, warnings

USAGE = __doc__.split("\n\n")[1]
KEYWORDS = set(keyword.kwlist)                         # every word that Python reserves
INT = r"0|[1-9][0-9]*"

class Unsupported(Exception): pass

# day1/tools/course_tokens.py has this function too. Keep the two the same.
def python_tokens(src):
    """The tokens that Python's tokenize finds, with the parentheses left for a parser to match. A ")" that closes nothing
    is one more token. A "(" that is never closed joins the lines down to the end of the text, and the statement ends
    there as usual: NEWLINE where its last line ends, then a DEDENT for each open block, and EOF."""
    rows, stray = src.split("\n"), {}                  # stray: each bracket that closes nothing, by its place
    while True:
        found, depth = [], 0
        try:
            for t in tokenize.generate_tokens(io.StringIO("\n".join(rows)).readline):
                if t.type == token.ERRORTOKEN and t.string[0] in "\"'":   # Python 3.11, for a string that is never closed
                    raise tokenize.TokenError("a string is never closed", t.start)
                if t.type == token.OP and t.string in "([{": depth += 1
                if t.type == token.OP and t.string in ")]}":
                    if depth == 0: break
                    depth -= 1
                found.append(t._replace(string=stray[t.start]) if t.start in stray else t)
            else: return found
            row, col = t.start                         # Python 3.11 would lose count from here on, so show it a comma
            stray[t.start] = t.string
            rows[row - 1] = rows[row - 1][:col] + "," + rows[row - 1][col + 1:]
        except tokenize.TokenError as e:
            if depth == 0 or "EOF in multi-line statement" not in e.args[0]: raise
            last = [t for t in found if t.type not in (tokenize.NL, tokenize.COMMENT)][-1].end[0]
            blocks = sum((t.type == token.INDENT) - (t.type == token.DEDENT) for t in found)
            end = (len(rows) + (rows[-1] != ""), 0)     # column 0 of the line after the last one
            rest = [(token.NEWLINE, (last, len(rows[last - 1])))]
            rest += [(token.DEDENT, end)] * blocks + [(token.ENDMARKER, end)]
            return found + [tokenize.TokenInfo(kind, "", place, place, "") for kind, place in rest]

def tokens(src):
    out = []
    for t in python_tokens(src):
        k = token.tok_name[t.exact_type]
        if k in ("COMMENT", "NL", "ENCODING"): continue
        text = t.string
        if k == "NAME" and text in KEYWORDS: k = "KEYWORD"
        elif k == "NUMBER" and re.fullmatch(INT, text): k = "INT"
        elif k == "ENDMARKER": k = "EOF"
        if k in ("NEWLINE", "INDENT", "DEDENT", "EOF"): text = ""
        out.append(f"{t.start[0]}:{t.start[1]} {k} {text}".rstrip())
    return out

def check_subset(src):
    """Checks on the text and its tokens, for things the tree cannot show. Raises Unsupported."""
    lines = src.split("\n")
    for n, line in enumerate(lines, 1):                # printable ASCII only: no tab, no accented letter, no emoji
        for ch in line:
            if ch == "\t": raise Unsupported(f"tab character on line {n}")
            if ch == "\r": raise Unsupported(f"carriage return without a line feed on line {n}")
            if not " " <= ch <= "~": raise Unsupported(f"character outside ASCII on line {n}: {ch!r}")
        if n <= 2 and re.match(r" *#.*?coding[:=] *[-\w.]+", line):
            raise Unsupported(f"comment on line {n} that Python reads as an encoding declaration")
        quote, i = None, 0                             # a backslash outside a string continues a line. Found here by hand,
        while i < len(line):                           # before the tokens: Python 3.11's tokenize module stumbles over some
            ch = line[i]
            if quote:
                if ch == "\\": i += 1                  # an escape: the next character belongs to it
                elif ch == quote: quote = None
            elif ch == "#": break                      # the rest of the line is a comment
            elif ch in "\"'": quote = ch
            elif ch == "\\": raise Unsupported(f"backslash outside a string on line {n}")
            i += 1
    try:
        check_tokens(src)
    except (tokenize.TokenError, SyntaxError):         # Python's parser has accepted the text, so only tokenize cannot read it
        raise Unsupported("text that Python's tokenize module cannot split into tokens")

def check_tokens(src):
    prev = last = None                                 # the kind of the token before; that token, if it is in the same statement
    for t in tokenize.generate_tokens(io.StringIO(src).readline):
        k = token.tok_name[t.exact_type]
        if k in ("COMMENT", "NL"): continue
        if k == "SEMI": raise Unsupported("semicolon")
        if k == "NUMBER" and not re.fullmatch(INT, t.string): raise Unsupported("number form " + t.string)
        if k == "NAME" and last and last.type == token.NUMBER and last.end == t.start: raise Unsupported("number followed directly by a word")
        if k == "NAME" and not re.fullmatch(r"[A-Za-z_][A-Za-z_0-9]*", t.string): raise Unsupported("name " + t.string)
        if k == "NAME" and t.string.startswith("__"): raise Unsupported(f"name {t.string}: names that start with two underscores belong to Python")
        if k == "STRING" or k.endswith("STRING_START"):  # one line, one kind of quote, and the five escapes \\ \' \" \n \t
            if not re.fullmatch(r"""("([^"\\\n]|\\[\\'"nt])*"|'([^'\\\n]|\\[\\'"nt])*')""", t.string) or t.string[:3] in ('"""', "'''"):
                raise Unsupported("string form")
            if prev == "STRING": raise Unsupported("adjacent strings")
        if prev == "COMMA" and k == "RPAR": raise Unsupported("trailing comma")
        if prev == "COLON" and k != "NEWLINE": raise Unsupported("block on the same line")
        last = None if k in ("NEWLINE", "INDENT", "DEDENT") else t
        prev = k

def parse(src, name="<program>"):
    """CPython's tree for a Mini-Python program. Raises SyntaxError, or Unsupported for Python that is not Mini-Python."""
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        tree = ast.parse(src)
        compile(src, name, "exec")                     # the compiler refuses a few things the parser accepts:
    check_subset(src)                                  # return outside a function, two parameters with one name
    for outer in ast.walk(tree):
        if not isinstance(outer, ast.Module) and any(isinstance(n, ast.FunctionDef) for n in ast.iter_child_nodes(outer)):
            raise Unsupported("def inside a block")
    return tree

BIN = {ast.Add:"+", ast.Sub:"-", ast.Mult:"*", ast.FloorDiv:"//", ast.Mod:"%", ast.Pow:"**"}
CMP = {ast.Eq:"==", ast.NotEq:"!=", ast.Lt:"<", ast.LtE:"<=", ast.Gt:">", ast.GtE:">="}

def sx(n):
    if isinstance(n, ast.Module): return "\n".join(sx(s) for s in n.body)
    if isinstance(n, ast.Expr): return sx(n.value)
    if isinstance(n, ast.Assign):
        if len(n.targets) != 1 or not isinstance(n.targets[0], ast.Name): raise Unsupported("assignment target")
        if (n.targets[0].lineno, n.targets[0].col_offset) != (n.lineno, n.col_offset): raise Unsupported("parentheses around the assigned name")
        return f"(= {n.targets[0].id} {sx(n.value)})"
    if isinstance(n, ast.If):
        s = f"(if {sx(n.test)} {block(n.body)}"
        return s + (f" {block(n.orelse)})" if n.orelse else ")")
    if isinstance(n, ast.While):
        if n.orelse: raise Unsupported("while/else")
        return f"(while {sx(n.test)} {block(n.body)})"
    if isinstance(n, ast.FunctionDef):
        a = n.args
        if a.defaults or a.vararg or a.kwarg or a.kwonlyargs or a.posonlyargs or n.decorator_list: raise Unsupported("def signature")
        if n.returns or getattr(n, "type_params", None) or any(p.annotation for p in a.args): raise Unsupported("type hint")
        return f"(def {n.name} ({' '.join(p.arg for p in a.args)}) {block(n.body)})"
    if isinstance(n, ast.Return): return f"(return {sx(n.value)})" if n.value else "(return)"
    if isinstance(n, ast.Pass): return "(pass)"
    if isinstance(n, ast.Break): return "(break)"
    if isinstance(n, ast.Continue): return "(continue)"
    if isinstance(n, ast.BinOp):
        if type(n.op) not in BIN: raise Unsupported(type(n.op).__name__)
        return f"({BIN[type(n.op)]} {sx(n.left)} {sx(n.right)})"
    if isinstance(n, ast.UnaryOp):
        if isinstance(n.op, ast.USub): return f"(neg {sx(n.operand)})"
        if isinstance(n.op, ast.Not): return f"(not {sx(n.operand)})"
        raise Unsupported(type(n.op).__name__)
    if isinstance(n, ast.BoolOp):                      # CPython flattens a or b or c; we nest to the left
        op = "and" if isinstance(n.op, ast.And) else "or"
        acc = sx(n.values[0])
        for v in n.values[1:]: acc = f"({op} {acc} {sx(v)})"
        return acc
    if isinstance(n, ast.Compare):
        if len(n.ops) != 1: raise Unsupported("chained comparison")
        if type(n.ops[0]) not in CMP: raise Unsupported(type(n.ops[0]).__name__)
        return f"({CMP[type(n.ops[0])]} {sx(n.left)} {sx(n.comparators[0])})"
    if isinstance(n, ast.Call):
        if n.keywords or not isinstance(n.func, ast.Name): raise Unsupported("call form")
        if (n.func.lineno, n.func.col_offset) != (n.lineno, n.col_offset): raise Unsupported("parentheses around the called name")
        return "(call " + " ".join([n.func.id] + [sx(a) for a in n.args]) + ")"
    if isinstance(n, ast.Name): return n.id
    if isinstance(n, ast.Constant):
        v = n.value
        if v is True or v is False or v is None: return str(v)
        if isinstance(v, int): return str(v)
        if isinstance(v, str): return '"' + v.replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n").replace("\t", "\\t") + '"'
        raise Unsupported(type(v).__name__ + " literal")
    raise Unsupported(type(n).__name__)

def block(stmts): return "(block " + " ".join(sx(s) for s in stmts) + ")"

# ---- The parse tree (CST): a program by the rules of the grammar, with every name, word and sign that is in it ----

class Cst:
    """A recursive-descent parser for the grammar in docs/mini-python.md. Python keeps no parse tree, so this is the
    course's. A tree is a list: a rule, then its parts in order. Every rule on the way down is there, also one that only
    passes its one part on: the 10 of a = 10 is an expression, a disjunction, and so on down to an atom. The words and
    signs of the language are in quotes, and the layout tokens NEWLINE, INDENT and DEDENT are left out.
    It checks nothing, so it reads only programs that parse and sx have accepted."""

    def __init__(self, src):
        toks = tokenize.generate_tokens(io.StringIO(src).readline)
        self.toks, self.at = [t for t in toks if t.type not in (token.COMMENT, token.NL)], 0

    def sees(self, *words):
        t = self.toks[self.at]
        return t.type in (token.NAME, token.OP) and t.string in words

    def take(self):
        t = self.toks[self.at]; self.at += 1
        if t.type == token.STRING: return sx(ast.parse(t.string, mode="eval").body)       # a string prints as in the AST
        return f'"{t.string}"' if t.type == token.OP or t.string in KEYWORDS - {"True", "False", "None"} else t.string

    def program(self):                                 # one tree for each statement and each def at the top
        trees = []
        while self.toks[self.at].type != token.ENDMARKER: trees.append(self.function_def() if self.sees("def") else self.statement())
        return trees

    def statement(self):
        if self.sees("if"): return ["statement", self.if_stmt()]
        if self.sees("while"): return ["statement", ["while_stmt", self.take(), self.expression(), self.take(), self.block()]]
        tree = ["statement", ["simple_stmt", self.simple()]]
        self.at += 1                                   # NEWLINE
        return tree

    def simple(self):                                  # what a simple_stmt can be
        if self.sees("pass", "break", "continue"): return self.take()
        if self.sees("return"):
            tree = ["return_stmt", self.take()]
            return tree if self.toks[self.at].type == token.NEWLINE else tree + [self.expression()]
        if self.toks[self.at + 1].string == "=": return ["assignment", self.take(), self.take(), self.expression()]
        return self.expression()

    def if_stmt(self):
        parts = [self.take(), self.expression(), self.take(), self.block()]
        while self.sees("elif"): parts += [self.take(), self.expression(), self.take(), self.block()]
        if self.sees("else"): parts += [self.take(), self.take(), self.block()]
        return ["if_stmt", *parts]

    def function_def(self):
        parts = [self.take(), self.take(), self.take()]                                   # def, the name and (
        if not self.sees(")"): parts.append(self.listed("params", self.take))
        return ["function_def", *parts, self.take(), self.take(), self.block()]

    def block(self):
        self.at += 2                                   # NEWLINE INDENT
        tree = ["block"]
        while self.toks[self.at].type != token.DEDENT: tree.append(self.statement())
        self.at += 1                                   # DEDENT
        return tree

    def listed(self, rule, part):                      # params and arguments: parts with a comma between two of them
        tree = [rule, part()]
        while self.sees(","): tree += [self.take(), part()]
        return tree

    def left(self, rule, part, *signs):                # sum ::= sum "+" term | sum "-" term | term, and the rules like it:
        tree = [rule, part()]                          # what was read so far is the left part of the next one
        while self.sees(*signs): tree = [rule, tree, self.take(), part()]
        return tree

    def expression(self): return ["expression", self.disjunction()]
    def disjunction(self): return self.left("disjunction", self.conjunction, "or")
    def conjunction(self): return self.left("conjunction", self.inversion, "and")
    def inversion(self): return ["inversion", self.take(), self.inversion()] if self.sees("not") else ["inversion", self.comparison()]

    def comparison(self):
        tree = ["comparison", self.sum()]
        return tree + [["compare_op", self.take()], self.sum()] if self.sees(*CMP.values()) else tree

    def sum(self): return self.left("sum", self.term, "+", "-")
    def term(self): return self.left("term", self.factor, "*", "//", "%")
    def factor(self): return ["factor", self.take(), self.factor()] if self.sees("-") else ["factor", self.power()]

    def power(self):
        tree = ["power", self.primary()]
        return tree + [self.take(), self.factor()] if self.sees("**") else tree

    def primary(self):
        if self.toks[self.at].type != token.NAME or self.toks[self.at + 1].string != "(": return ["primary", self.atom()]
        tree = ["primary", self.take(), self.take()]                                      # a call: the name and (
        if not self.sees(")"): tree.append(self.listed("arguments", self.expression))
        return tree + [self.take()]

    def atom(self): return ["atom", self.take(), self.expression(), self.take()] if self.sees("(") else ["atom", self.take()]

def collapsed(n, indent=0):
    """A parse tree as an outline, one line for each chain of rules. A chain goes down for as long as a rule has one part
    and that part is a rule too. Its line has the first rule, the last, and how many levels down the last one is."""
    if isinstance(n, str): return " " * indent + n     # a token
    line, levels = " " * indent + n[0], 0
    while len(n) == 2 and not isinstance(n[1], str): n, levels = n[1], levels + 1
    if levels: line += f" ... {n[0]} ({levels} level{'s' if levels > 1 else ''})"
    return "\n".join([line] + [collapsed(part, indent + 2) for part in n[1:]])

# ---- Reading and formatting S-expressions (works on the oracle's trees and on a student's) ----

def read_all(text):
    """Text -> list of trees. A tree is a str (atom) or a list of trees."""
    toks = re.findall(r'"(?:[^"\\]|\\.)*"|[()]|[^\s()]+', text)
    pos = 0
    def read():
        nonlocal pos
        t = toks[pos]; pos += 1
        if t != "(": return t
        items = []
        while toks[pos] != ")": items.append(read())
        pos += 1
        return items
    trees = []
    while pos < len(toks): trees.append(read())
    return trees

def flat(n):
    """A tree on one line."""
    out = []
    def write(n):                                      # piece by piece, so that a very deep tree works too
        if isinstance(n, str): out.append(n); return
        out.append("(")
        for i, c in enumerate(n):
            if i: out.append(" ")
            write(c)
        out.append(")")
    write(n)
    return "".join(out)

KEEP = {"def": 2, "if": 1, "while": 1, "block": 0}     # statement forms always break; this many arguments stay on line 1
RULES = set("""statement simple_stmt assignment return_stmt if_stmt while_stmt function_def params expression disjunction
               conjunction inversion comparison compare_op sum term factor power primary arguments atom
               expr""".split())                        # the rules a parse tree names. expr is in a student's tree from Day 2

def pretty(n, indent=0, width=100):
    """Statement forms get one line per statement. Expressions stay on one line unless they pass the width."""
    if isinstance(n, str) or not n: return flat(n)
    head = n[0] if isinstance(n[0], str) else None
    if head in RULES: return pretty_rule(n, indent)
    if head not in KEEP and indent + len(flat(n)) <= width: return flat(n)
    keep = 1 + KEEP.get(head, 1 if head in ("call", "=") else 0)
    pad = "\n" + " " * (indent + 2)
    return "(" + " ".join(flat(c) for c in n[:keep]) + "".join(pad + pretty(c, indent + 2, width) for c in n[keep:]) + ")"

def pretty_rule(n, indent, width=60):
    """A node of a parse tree stays on one line if it is short. If not, each part gets a line, after the words that open it."""
    pad = "\n" + " " * (indent + 2)
    if any(c[:1] == ["block"] for c in n):             # a block has lines of its own, and so has a long test.
        out, new_line = "(" + n[0], False              # What follows one of them starts a new line
        for c in n[1:]:
            own = c[:1] == ["block"] or not isinstance(c, str) and indent + len(flat(c)) > width
            out += (pad if own or new_line else " ") + (pretty(c, indent + 2) if own else flat(c))
            new_line = own
        return out + ")"
    if indent + len(flat(n)) <= width: return flat(n)
    if len(n) == 2: return f"({n[0]} {pretty(n[1], indent)})"                             # rules with one part stay together
    keep = next((i for i, c in enumerate(n) if not isinstance(c, str)), len(n))
    return "(" + " ".join(n[:keep]) + "".join(pad + pretty(c, indent + 2) for c in n[keep:]) + ")"

def wrong(what): sys.exit(f"oracle.py: {what}\n{USAGE}")

def arguments(args):
    """The command line -> the mode, its flag or None, the file or None. A wrong one ends the program."""
    if not args: sys.exit(USAGE)
    mode, flags, files = args[0], [a for a in args[1:] if a[:1] == "-"], [a for a in args[1:] if a[:1] != "-"]
    if mode not in ("tokens", "ast", "cst", "fmt"): wrong(f"there is no mode {mode}")
    for flag in flags:
        if flag not in {"ast": ["--pretty"], "cst": ["--pretty", "--collapsed"]}.get(mode, []): wrong(f"{mode} has no flag {flag}")
    if len(set(flags)) > 1: wrong("--pretty and --collapsed do not go together")
    if len(files) > 1: wrong(f"one file at a time, not {len(files)}")
    if not files and mode != "fmt": wrong(f"{mode} needs a file")
    return mode, flags[0] if flags else None, files[0] if files else None

if __name__ == "__main__":
    sys.setrecursionlimit(10000)                       # a long elif chain or a long sum makes a deep tree
    mode, flag, path = arguments(sys.argv[1:])
    try:
        if mode == "fmt":                              # pretty-print any S-expressions
            text = open(path).read() if path else sys.stdin.read()
            try: trees = read_all(text)
            except IndexError: print("fmt: a parenthesis is never closed"); sys.exit(1)   # the text ends inside a list
            print("\n".join(pretty(t) for t in trees)); sys.exit(0)
        src = open(path, encoding="utf-8-sig", newline="").read().replace("\r\n", "\n")   # utf-8-sig skips a byte order mark
        if mode == "tokens": print("\n".join(tokens(src)))
        else:
            out = sx(parse(src, path))                 # cst needs it too: it refuses what is not Mini-Python
            show = {None: flat, "--pretty": pretty, "--collapsed": collapsed}[flag]
            if mode == "cst": print("\n".join(show(t) for t in Cst(src).program()))
            else: print("\n".join(pretty(t) for t in read_all(out)) if flag else out)
    except Unsupported as e:
        print(f"UNSUPPORTED: {e}"); sys.exit(2)
    except SyntaxError as e:
        print(f"SYNTAX ERROR line {e.lineno}"); sys.exit(1)
    except tokenize.TokenError as e:                   # for example a string that is never closed
        print(f"SYNTAX ERROR line {e.args[1][0]}"); sys.exit(1)
    except UnicodeDecodeError:
        print("UNSUPPORTED: the file is not ASCII text"); sys.exit(2)
    except RecursionError:
        print("UNSUPPORTED: the program is nested too deep for oracle.py"); sys.exit(2)
