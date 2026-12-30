using Tokenizer;

namespace Parser;

/*
The nodes of the parse tree (CST: concrete syntax tree).

>> Every node is a Node. Its class says what type it is: a SumNode is a sum, an AtomNode is an atom.
   There is one class for each of the 23 rules of the grammar (the nonterminals), with its rule above it.
>> Value: the text of the token the node stands for: "x", "42", "if", "+".
   A TokenNode is one token, so it has one. A rule's node is made of parts, so its Value is empty
   and its tokens are among its Children.
>> Children: the node's parts, in the order its rule writes them, keywords and signs included:
   an if_stmt has "if", an expression, ":" and a block. A token has none.
   A NewlineNode ends a simple statement or starts a block. INDENT, DEDENT and EOF are left out of the tree.
>> FailNode is what a parse method returns when its rule does not match. It never goes in the tree.

Making one:
    new SumNode(left, new TokenNode(plus), right)
or start it empty and add the parts as you read them:
    BlockNode block = new();
    block.Children.Add(statement);
Checking what one is:
    if(node is FailNode)
*/

public abstract class Node
{
    public string Value { get; }
    public List<Node> Children { get; } = new();

    protected Node(string value, params Node[] children)
    {
        Value = value;
        Children.AddRange(children);
    }

    protected Node(params Node[] children) : this("", children) {}
}

// ---------------------- terminals ----------------------

// One token, as a leaf of the tree. Its Value is the token's text
public class TokenNode(Token token) : Node(token.Text)
{
    public TokenTypes TokenType { get; } = token.Type;
}

// A NEWLINE token: the end of a simple statement (statement ::= simple_stmt NEWLINE),
// or the start of a block (block ::= NEWLINE INDENT statement+ DEDENT)
// Its Value is the token's text: "\n", "\r\n", or "" at the end of the file.
public class NewlineNode(Token token) : TokenNode(token);

// ---------------------- failure ----------------------

// What a parse method returns when none of its rule's alternatives match the tokens.
// Its Value says what was expected and what was found.
public class FailNode(string expected, Token found) : Node($"expected {expected}, found {found.Type} '{found.Text}'")
{
    public string Expected { get; } = expected;   // what the rule needed: "\")\"", "an expression", ...
    public Token Found { get; } = found;          // the token it got instead
}

// ---------------------- statements ----------------------

// program ::=
//     (statement | function_def)* EOF
public class ProgramNode(params Node[] children) : Node(children);

// statement ::=
//     simple_stmt NEWLINE
//   | if_stmt
//   | while_stmt
public class StatementNode(params Node[] children) : Node(children);

// simple_stmt ::=
//     assignment
//   | expression
//   | return_stmt
//   | "pass"
public class SimpleStmtNode(params Node[] children) : Node(children);

// assignment ::=
//     NAME "=" expression
public class AssignmentNode(params Node[] children) : Node(children);

// return_stmt ::=
//     "return" expression?
public class ReturnStmtNode(params Node[] children) : Node(children);

// if_stmt ::=
//     "if" expression ":" block
//     ("elif" expression ":" block)*
//     ("else" ":" block)?
public class IfStmtNode(params Node[] children) : Node(children);

// while_stmt ::=
//     "while" expression ":" block
public class WhileStmtNode(params Node[] children) : Node(children);

// function_def ::=
//     "def" NAME "(" params? ")" ":"
//     block
public class FunctionDefNode(params Node[] children) : Node(children);

// params ::=
//     NAME ("," NAME)*
public class ParamsNode(params Node[] children) : Node(children);

// block ::=
//     NEWLINE INDENT statement+ DEDENT
public class BlockNode(params Node[] children) : Node(children);

// ---------------------- expressions: loosest first ----------------------

// expression ::=
//     disjunction
public class ExpressionNode(params Node[] children) : Node(children);

// disjunction ::=
//     disjunction "or" conjunction
//   | conjunction
public class DisjunctionNode(params Node[] children) : Node(children);

// conjunction ::=
//     conjunction "and" inversion
//   | inversion
public class ConjunctionNode(params Node[] children) : Node(children);

// inversion ::=
//     "not" inversion
//   | comparison
public class InversionNode(params Node[] children) : Node(children);

// comparison ::=
//     sum compare_op sum
//   | sum
public class ComparisonNode(params Node[] children) : Node(children);

// compare_op ::=
//     "==" | "!=" | "<"
//   | "<=" | ">" | ">="
public class CompareOpNode(params Node[] children) : Node(children);

// sum ::=
//     sum "+" term
//   | sum "-" term
//   | term
public class SumNode(params Node[] children) : Node(children);

// term ::=
//     term "*" factor
//   | term "//" factor
//   | term "%" factor
//   | factor
public class TermNode(params Node[] children) : Node(children);

// factor ::=
//     negation
//   | power
public class FactorNode(params Node[] children) : Node(children);

// negation ::=
//     "-" factor
public class NegationNode(params Node[] children) : Node(children);

// power ::=
//     primary "**" factor
//   | primary
public class PowerNode(params Node[] children) : Node(children);

// primary ::=
//     NAME "(" arguments? ")"
//   | atom
public class PrimaryNode(params Node[] children) : Node(children);
public class CallNode(params Node[] children) : Node(children);

// arguments ::=
//     expression ("," expression)*

public class ArgumentsNode(params Node[] children) : Node(children);

// atom ::=
//     NAME
//   | INT
//   | STRING
//   | "True"
//   | "False"
//   | "None"
//   | "(" expression ")"
public class AtomNode(params Node[] children) : Node(children);

public class NoExpressionNode(params Node[] children) : Node(children);

