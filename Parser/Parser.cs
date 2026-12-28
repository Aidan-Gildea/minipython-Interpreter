using System.Reflection.Metadata.Ecma335;
using System.Runtime.CompilerServices;
using Tokenizer;

namespace Parser;

/*
The grammar of Mini-Python: 23 rules, from the spec (spec/Mini-Python-Reference-v2.pdf)

program ::=
    (statement | function_def)* EOF

statement ::=
    simple_stmt NEWLINE
  | if_stmt
  | while_stmt

simple_stmt ::=
    assignment
  | expression
  | return_stmt
  | "pass"

assignment ::=
    NAME "=" expression

return_stmt ::=
    "return" expression?

if_stmt ::=
    "if" expression ":" block
    ("elif" expression ":" block)*
    ("else" ":" block)?

while_stmt ::=
    "while" expression ":" block

function_def ::=
    "def" NAME "(" params? ")" ":"
    block

params ::=
    NAME ("," NAME)*

block ::=
    NEWLINE INDENT statement+ DEDENT

expression ::=
    disjunction

disjunction ::=
    disjunction "or" conjunction
  | conjunction

conjunction ::=
    conjunction "and" inversion
  | inversion

inversion ::=
    "not" inversion
  | comparison

comparison ::=
    sum compare_op sum
  | sum

compare_op ::=
    "==" | "!=" | "<"
  | "<=" | ">" | ">="

sum ::=
    sum "+" term
  | sum "-" term
  | term

term ::=
    term "*" factor
  | term "//" factor
  | term "%" factor
  | factor

factor ::=
    "-" factor
  | power

power ::=
    primary "**" factor
  | primary

primary ::=
    NAME "(" arguments? ")"
  | atom

arguments ::=
    expression ("," expression)*

atom ::=
    NAME
  | INT
  | STRING
  | "True"
  | "False"
  | "None"
  | "(" expression ")"

How to read it: | separates alternatives. x? may be left out, x* comes any number of times (or none),
x+ one or more times. Words in capitals are tokens; words in small letters are rules.
*/


public class MinipythonParser
{
    public Node root;

    // for backtracking
    public int TokenPointer; 
    public Token[] Tokens; 
    

    public MinipythonParser(List<Token> tokens)
    {
        Tokens = tokens.ToArray();
    }


    // --------------------- TOKEN MANIPULATION --------------------
    public Token Consume()
    {
        Token returnToken = Tokens[TokenPointer];
        TokenPointer++;
        return returnToken;
    }

    // the next token, without taking it
    public Token Peek()
    {
        return Tokens[TokenPointer];
    }

    // is this token the keyword word? ("while", "or", "not", ...)
    public static bool IsKeyword(Token token, string word)
    {
        return token.Type == TokenTypes.KEYWORD && token.Text == word;
    }


    // --------------------- TOP LEVEL FUNCTIONS ------------------- 
    public bool VerifyEOF() // verify lexing outputs tokens ending in EOF rather than CATCHALL :(
    {
        return Tokens[^1].Type is not TokenTypes.CATCHALL; 
    }

    public Node Parse()
    {
        // parse thru tokens and construct AST

        root = Program();
        return root;
        
    }

    // ---------------------- PARSING FUNCTIONS ---------------------
    private Node Program()
    {
        // program ::=
        //    (statement | function_def)* EOF

        int storedTokenPointer = TokenPointer;
        ProgramNode returnNode = new();

        while(Tokens[TokenPointer].Type != TokenTypes.EOF)
        {
            
            Node statementNode = Statement();
            if(statementNode is not FailNode)
            {
                returnNode.Children.Add(statementNode);
                storedTokenPointer = TokenPointer;
                continue;
            }
            else // fail, backtrack
            {
                TokenPointer = storedTokenPointer;
            }

            Node functionDef = FunctionDef();
            if(functionDef is not FailNode)
            {
                returnNode.Children.Add(functionDef);
                storedTokenPointer = TokenPointer;
                continue;
            }
            else
            {
                TokenPointer = storedTokenPointer; // both failed
                return new FailNode("a statement or def", Tokens[TokenPointer]);
            }
        }

        return returnNode;
        
    }

    

    

    private Node Statement()
    {
        // statement ::=
        //    simple_stmt NEWLINE
        // | if_stmt
        // | while_stmt

        int storedTokenPointer = TokenPointer; 
        Node returnNode = new StatementNode();

        
        // ----- simple_stmt --------
        Node el_node = Simple_stmt();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer;
        }
        else
        {
            Token NextToken = Consume();
            if(NextToken.Type == TokenTypes.NEWLINE)
            {
                returnNode.Children.Add(el_node);
                returnNode.Children.Add(new NewlineNode(NextToken));
                return returnNode;
            }
            else
            {
                TokenPointer = storedTokenPointer;
            }
            
        }
        
        // ------ if_stmt ------
        el_node = If_stmt();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }
        else // fail, backtrack
        {
            TokenPointer = storedTokenPointer;
        }


        // ------ while_stmt -------
        el_node = while_stmt();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // want to say which token it failed on gng
        return new FailNode("yh u failed blud", Tokens[TokenPointer]);
    }
    
    private Node Simple_stmt()
    {
        // simple_stmt ::=
        //    assignment
        // | expression
        // | return_stmt
        // | "pass"

        int storedTokenPointer = TokenPointer;
        Node returnNode = new SimpleStmtNode();


        Node el_node = Assignment();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }
        else // fail, backtrack
        {
            TokenPointer = storedTokenPointer;
        }


        // ------ expression ------
        el_node = Expression();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }
        else // fail, backtrack
        {
            TokenPointer = storedTokenPointer;
        }


        // ------ return_stmt ------
        el_node = Return_stmt();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }
        else // fail, backtrack
        {
            TokenPointer = storedTokenPointer;
        }


        // ------ "pass" -------
        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.KEYWORD && NextToken.Text == "pass")
        {
            returnNode.Children.Add(new TokenNode(NextToken));
            return returnNode;
        }

        TokenPointer = storedTokenPointer;
        return new FailNode("a simple statement", Tokens[TokenPointer]);
    }

    private Node Assignment()
    {
        // assignment ::=
        //    NAME "=" expression

        int storedTokenPointer = TokenPointer;
        Node returnNode = new AssignmentNode();


        // ----- NAME --------
        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.NAME)
        {
            returnNode.Children.Add(new TokenNode(NextToken));

            // ----- "=" --------
            NextToken = Consume();
            if(NextToken.Type == TokenTypes.EQUAL)
            {
                returnNode.Children.Add(new TokenNode(NextToken));

                // ----- expression --------
                Node el_node = Expression();
                if(el_node is not FailNode)
                {
                    returnNode.Children.Add(el_node);
                    return returnNode;
                }
            }
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("an assignment", Tokens[TokenPointer]);
    }

    private Node while_stmt()
    {
        // while_stmt ::=
        //    "while" expression ":" block

        int storedTokenPointer = TokenPointer;
        Node returnNode = new WhileStmtNode();


        // ----- "while" --------
        Token NextToken = Consume();
        if(IsKeyword(NextToken, "while"))
        {
            returnNode.Children.Add(new TokenNode(NextToken));

            // ----- expression --------
            Node el_node = Expression();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(el_node);

                // ----- ":" --------
                NextToken = Consume();
                if(NextToken.Type == TokenTypes.COLON)
                {
                    returnNode.Children.Add(new TokenNode(NextToken));

                    // ----- block --------
                    el_node = Block();
                    if(el_node is not FailNode)
                    {
                        returnNode.Children.Add(el_node);
                        return returnNode;
                    }
                }
            }
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a while statement", Tokens[TokenPointer]);
    }

    private Node Block()
    {
        // block ::=
        //    NEWLINE INDENT statement+ DEDENT

        int storedTokenPointer = TokenPointer;
        Node returnNode = new BlockNode();


        // ----- NEWLINE --------
        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.NEWLINE)
        {
            returnNode.Children.Add(new NewlineNode(NextToken));

            // ----- INDENT: not put in the tree --------
            NextToken = Consume();
            if(NextToken.Type == TokenTypes.INDENT)
            {
                // ----- statement+ : the first one, which must be there --------
                Node el_node = Statement();
                if(el_node is not FailNode)
                {
                    returnNode.Children.Add(el_node);

                    // ----- then any number more, until the DEDENT --------
                    int storedStatementPointer = TokenPointer;
                    while(Tokens[TokenPointer].Type != TokenTypes.DEDENT)
                    {
                        el_node = Statement();
                        if(el_node is not FailNode)
                        {
                            returnNode.Children.Add(el_node);
                            storedStatementPointer = TokenPointer;
                            continue;
                        }
                        else // fail, backtrack: a line in the block is not a statement
                        {
                            TokenPointer = storedStatementPointer;
                            break;
                        }
                    }

                    // ----- DEDENT: not put in the tree --------
                    NextToken = Consume();
                    if(NextToken.Type == TokenTypes.DEDENT)
                    {
                        return returnNode;
                    }
                }
            }
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a block", Tokens[TokenPointer]);
    }

    private Node Expression()
    {
        // expression ::=
        //    disjunction

        int storedTokenPointer = TokenPointer;
        Node returnNode = new ExpressionNode();


        // ----- disjunction --------
        Node el_node = Disjunction();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("an expression", Tokens[TokenPointer]);
    }

    private Node Disjunction()
    {
        // disjunction ::=
        //    disjunction "or" conjunction
        // | conjunction
        

        // the problem is that it gives stack oveflow if you directly translate the grammar in the way
        // i have done above. 

        // the solution is to figure out what the actual possible states of the grammar are. 
        // conjunction
        // conjunction "or" conjunction
        // conjunction "or" conjunction "or" etc
        // lowk it i think
        
        // therefore you translate that grammar. 

        // The first alternative starts with disjunction itself (left recursion): calling Disjunction()
        // first thing would call itself forever. So it is read as a loop instead: a conjunction,
        // then ("or" conjunction) for as long as they come. Each time, everything read so far becomes
        // the left side, so a or b or c is (a or b) or c, the way the grammar says.

        int storedTokenPointer = TokenPointer;


        // ----- conjunction --------
        Node el_node = Conjunction();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a disjunction", Tokens[TokenPointer]);
        }
        Node returnNode = new DisjunctionNode(el_node);


        // ----- ("or" conjunction)* --------
        while(IsKeyword(Peek(), "or"))
        {
            int beforeOperator = TokenPointer;
            Token NextToken = Consume();
            el_node = Conjunction();
            if(el_node is FailNode)
            {
                TokenPointer = beforeOperator; // "or" with nothing after it: leave it unread
                break;
            }
            returnNode = new DisjunctionNode(returnNode, new TokenNode(NextToken), el_node);
        }

        return returnNode;
    }

    private Node Conjunction()
    {
        // conjunction ::=
        //    conjunction "and" inversion
        // | inversion
        //
        // Left recursion, read as a loop: see Disjunction()

        int storedTokenPointer = TokenPointer;


        // ----- inversion --------
        Node el_node = Inversion();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a conjunction", Tokens[TokenPointer]);
        }
        Node returnNode = new ConjunctionNode(el_node);


        // ----- ("and" inversion)* --------
        while(IsKeyword(Peek(), "and"))
        {
            int beforeOperator = TokenPointer;
            Token NextToken = Consume();
            el_node = Inversion();
            if(el_node is FailNode)
            {
                TokenPointer = beforeOperator; // "and" with nothing after it: leave it unread
                break;
            }
            returnNode = new ConjunctionNode(returnNode, new TokenNode(NextToken), el_node);
        }

        return returnNode;
    }

    private Node Inversion()
    {
        // inversion ::=
        //    "not" inversion
        // | comparison

        int storedTokenPointer = TokenPointer;
        Node returnNode = new InversionNode();
        Node el_node;


        // ----- "not" inversion --------
        Token NextToken = Consume();
        if(IsKeyword(NextToken, "not"))
        {
            el_node = Inversion();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(new TokenNode(NextToken));
                returnNode.Children.Add(el_node);
                return returnNode;
            }
        }
        TokenPointer = storedTokenPointer; // fail, backtrack


        // ----- comparison --------
        el_node = Comparison();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("an inversion", Tokens[TokenPointer]);
    }

    private Node Comparison()
    {
        // comparison ::=
        //    sum compare_op sum
        // | sum
        //
        // Both alternatives start with a sum, so it is read once. Then, if a compare_op and
        // another sum follow, it is the first alternative. If not, it is the second: just the sum.

        int storedTokenPointer = TokenPointer;
        Node returnNode = new ComparisonNode();


        // ----- sum --------
        Node el_node = Sum();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a comparison", Tokens[TokenPointer]);
        }
        returnNode.Children.Add(el_node);


        // ----- compare_op sum, if they come --------
        int afterSum = TokenPointer;
        Node compareOp = Compare_op();
        if(compareOp is not FailNode)
        {
            el_node = Sum();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(compareOp);
                returnNode.Children.Add(el_node);
                return returnNode;
            }
        }
        TokenPointer = afterSum; // they don't: the comparison is just the sum

        return returnNode;
    }

    private Node Compare_op()
    {
        // compare_op ::=
        //    "==" | "!=" | "<"
        // | "<=" | ">" | ">="

        int storedTokenPointer = TokenPointer;
        Node returnNode = new CompareOpNode();


        Token NextToken = Consume();
        if(NextToken.Type is TokenTypes.EQEQUAL or TokenTypes.NOTEQUAL or TokenTypes.LESS
                          or TokenTypes.LESSEQUAL or TokenTypes.GREATER or TokenTypes.GREATEREQUAL)
        {
            returnNode.Children.Add(new TokenNode(NextToken));
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a comparison operator", Tokens[TokenPointer]);
    }

    private Node Sum()
    {
        // sum ::=
        //    sum "+" term
        // | sum "-" term
        // | term
        //
        // Left recursion, read as a loop: see Disjunction(). 8 - 3 - 2 is (8 - 3) - 2

        int storedTokenPointer = TokenPointer;


        // ----- term --------
        Node el_node = Term();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a sum", Tokens[TokenPointer]);
        }
        Node returnNode = new SumNode(el_node);


        // ----- ("+" term | "-" term)* --------
        while(Peek().Type is TokenTypes.PLUS or TokenTypes.MINUS)
        {
            int beforeOperator = TokenPointer;
            Token NextToken = Consume();
            el_node = Term();
            if(el_node is FailNode)
            {
                TokenPointer = beforeOperator; // a sign with nothing after it: leave it unread
                break;
            }
            returnNode = new SumNode(returnNode, new TokenNode(NextToken), el_node);
        }

        return returnNode;
    }

    private Node Term()
    {
        // term ::=
        //    term "*" factor
        // | term "//" factor
        // | term "%" factor
        // | factor
        //
        // Left recursion, read as a loop: see Disjunction()

        int storedTokenPointer = TokenPointer;


        // ----- factor --------
        Node el_node = Factor();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a term", Tokens[TokenPointer]);
        }
        Node returnNode = new TermNode(el_node);


        // ----- ("*" factor | "//" factor | "%" factor)* --------
        while(Peek().Type is TokenTypes.STAR or TokenTypes.DOUBLESLASH or TokenTypes.PERCENT)
        {
            int beforeOperator = TokenPointer;
            Token NextToken = Consume();
            el_node = Factor();
            if(el_node is FailNode)
            {
                TokenPointer = beforeOperator; // a sign with nothing after it: leave it unread
                break;
            }
            returnNode = new TermNode(returnNode, new TokenNode(NextToken), el_node);
        }

        return returnNode;
    }

    private Node Factor()
    {
        // factor ::=
        //    negation
        // | power

        int storedTokenPointer = TokenPointer;
        Node returnNode = new FactorNode();


        // ----- negation --------
        Node el_node = Negation();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }
        else // fail, backtrack
        {
            TokenPointer = storedTokenPointer;
        }


        // ----- power --------
        el_node = Power();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a factor", Tokens[TokenPointer]);
    }

    private Node Negation()
    {
        // negation ::= "-" factor

        int storedTokenPointer = TokenPointer;
        Node returnNode = new NegationNode();


        // ----- "-" --------
        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.MINUS)
        {
            returnNode.Children.Add(new TokenNode(NextToken));

            // ----- factor: may be a negation again, as in --x --------
            Node el_node = Factor();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(el_node);
                return returnNode;
            }
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a negation", Tokens[TokenPointer]);
    }

    private Node Power()
    {
        // power ::=
        //    primary "**" factor
        // | primary
        //
        // Both alternatives start with a primary: read it once, then see if "**" factor follows.
        // The right side is a factor, which may be a power again: 2 ** 3 ** 2 is 2 ** (3 ** 2)

        int storedTokenPointer = TokenPointer;
        Node returnNode = new PowerNode();


        // ----- primary --------
        Node el_node = Primary();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("a power", Tokens[TokenPointer]);
        }
        returnNode.Children.Add(el_node);


        // ----- "**" factor, if they come --------
        int afterPrimary = TokenPointer;
        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.DOUBLESTAR)
        {
            el_node = Factor();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(new TokenNode(NextToken));
                returnNode.Children.Add(el_node);
                return returnNode;
            }
        }
        TokenPointer = afterPrimary; // they don't: the power is just the primary

        return returnNode;
    }

    private Node Primary()
    {
        // primary ::=
        //    call
        // | atom

        int storedTokenPointer = TokenPointer;
        Node returnNode = new PrimaryNode();


        // ----- NAME "(" arguments? ")" : a call --------
        
        Node el_node = Call();

        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
        }
        else
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }


        // ----- atom --------
        el_node = Atom();
        if(el_node is not FailNode)
        {
            returnNode.Children.Add(el_node);
            return returnNode;
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("a primary", Tokens[TokenPointer]);
    }

    private Node Call()
    {
        // call ::= NAME "(" arguments? ")"

        int storedTokenPointer = TokenPointer;
        Node returnNode = new CallNode();

        Node el_node;

        Token NextToken = Consume();
        if(NextToken.Type == TokenTypes.NAME)
        {
            returnNode.Children.Add(new TokenNode(NextToken));

            // ----- "(" --------
            NextToken = Consume();
            if(NextToken.Type == TokenTypes.LPAR)
            {
                returnNode.Children.Add(new TokenNode(NextToken));

                // ----- arguments? : try them; if they aren't there, carry on without them --------
                int beforeArguments = TokenPointer;
                el_node = Arguments();
                if(el_node is not FailNode)
                {
                    returnNode.Children.Add(el_node);
                }
                else
                {
                    TokenPointer = beforeArguments;
                    return new FailNode("a primary", Tokens[TokenPointer]);
                }

                // ----- ")" --------
                NextToken = Consume();
                if(NextToken.Type == TokenTypes.RPAR)
                {
                    returnNode.Children.Add(new TokenNode(NextToken));
                    return returnNode;
                }
                else
                {    
                    TokenPointer = storedTokenPointer;
                    returnNode = new FailNode("son... call", Tokens[TokenPointer]); 
                }
            }
            else
            {
                TokenPointer = storedTokenPointer;
                returnNode = new FailNode("son... call", Tokens[TokenPointer]);
            }
        }
        else
        {
            TokenPointer = storedTokenPointer;
            returnNode = new FailNode("son... call", Tokens[TokenPointer]);
        }
        return returnNode;


    }

    private Node Arguments()
    {
        // arguments ::=
        //    expression ("," expression)*

        int storedTokenPointer = TokenPointer;
        Node returnNode = new ArgumentsNode();


        // ----- expression --------
        Node el_node = Expression();
        if(el_node is FailNode)
        {
            TokenPointer = storedTokenPointer; // fail, backtrack
            return new FailNode("arguments", Tokens[TokenPointer]);
        }
        returnNode.Children.Add(el_node);


        // ----- ("," expression)* --------
        while(Peek().Type == TokenTypes.COMMA)
        {
            int beforeComma = TokenPointer;
            Token NextToken = Consume();
            el_node = Expression();
            if(el_node is FailNode)
            {
                TokenPointer = beforeComma; // a comma with nothing after it: leave it unread
                break;
            }
            returnNode.Children.Add(new TokenNode(NextToken));
            returnNode.Children.Add(el_node);
        }

        return returnNode;
    }

    private Node Atom()
    {
        // atom ::=
        //    NAME
        // | INT
        // | STRING
        // | "True"
        // | "False"
        // | "None"
        // | "(" expression ")"

        int storedTokenPointer = TokenPointer;
        Node returnNode = new AtomNode();


        // ----- NAME, INT, "True", "False", "None": one token --------
        // (STRING too, once the tokenizer makes STRING tokens)
        Token NextToken = Consume();
        if(NextToken.Type is TokenTypes.NAME or TokenTypes.INT
           || IsKeyword(NextToken, "True") || IsKeyword(NextToken, "False") || IsKeyword(NextToken, "None"))
        {
            returnNode.Children.Add(new TokenNode(NextToken));
            return returnNode;
        }


        // ----- "(" expression ")" --------
        if(NextToken.Type == TokenTypes.LPAR)
        {
            returnNode.Children.Add(new TokenNode(NextToken));

            // ----- expression --------
            Node el_node = Expression();
            if(el_node is not FailNode)
            {
                returnNode.Children.Add(el_node);

                // ----- ")" --------
                NextToken = Consume();
                if(NextToken.Type == TokenTypes.RPAR)
                {
                    returnNode.Children.Add(new TokenNode(NextToken));
                    return returnNode;
                }
            }
        }

        TokenPointer = storedTokenPointer; // fail, backtrack
        return new FailNode("an atom", Tokens[TokenPointer]);
    }

    public Node ASTify()
    {
        /*
        Process: 
        Drop: 
        AtomNode, CallNode -> '(', ')'
        FunctionDefNode -> '(', ')', ':'
        ArgumentsNode, ParamsNode -> ','
        IfStmtNode, WhileStmtNode -> ':'
        StatementNode, BlockNode -> NEWLINE
        NegationNode -> '-'
        */

        Drop(root);
        Collapse(root);


        // TODO: hoist

        return root;
    }

    private void Collapse(Node currNode)
    {
        for(int i = 0; i < currNode.Children.Count; i++)
        {
            // keep pulling the grandchild up until theres something u should keep
            while(currNode.Children[i].Children.Count == 1 && !MustKeep(currNode.Children[i]))
            {
                currNode.Children[i] = currNode.Children[i].Children[0];
            }

            Collapse(currNode.Children[i]); // go down
        }
    }

    // these mean something even with only one child
    private static bool MustKeep(Node node)
    {
        return node is BlockNode or CallNode or ArgumentsNode or ParamsNode or ReturnStmtNode or NegationNode;
    }

    private void Drop(Node currNode)
    {
        /*
        Process: 
        Drop: 
        AtomNode, CallNode -> '(', ')'
        FunctionDefNode -> '(', ')', ':'
        ArgumentsNode, ParamsNode -> ','
        IfStmtNode, WhileStmtNode -> ':'
        StatementNode, BlockNode -> NEWLINE
        NegationNode -> '-'
        */

        // instead of recursing over all the nodes, what you do instead is in every node definition
        // it has its own cleanup function (for those nodes that need it)
        // you call it on the first node, it clean up and then calls on all its children. 


        if (currNode is AtomNode or CallNode)
        {
            currNode.Children.RemoveAll(n => n.Value == "(" || n.Value == ")");
        }
        else if (currNode is FunctionDefNode)
        {
            currNode.Children.RemoveAll(n => n.Value == "(" || n.Value == ")" || n.Value == ":");
        }
        else if (currNode is ArgumentsNode or ParamsNode)
        {
            currNode.Children.RemoveAll(n => n.Value == ",");
        }
        else if (currNode is IfStmtNode or WhileStmtNode)
        {
            currNode.Children.RemoveAll(n => n.Value == ":");
        }
        else if (currNode is StatementNode or BlockNode)
        {
            // by class, not Value: a newline's Value can be "\n", "\r\n" or "", and every rule's node has "" too
            currNode.Children.RemoveAll(n => n is NewlineNode);
        }
        else if (currNode is NegationNode)
        {
            currNode.Children.RemoveAll(n => n.Value == "-");
        }

        // then do the same for everything below this node
        foreach (Node child in currNode.Children)
        {
            Drop(child);
        }
    }


    // ---------------------- NOT YET IMPLEMENTED ---------------------
    // These fail instead of throwing: the parser tries If_stmt() and Return_stmt() on the way to
    // other statements (on a while loop, for one), so they must fail and let it try the next alternative.
    private Node FunctionDef()
    {
        return new FailNode("a def (not implemented yet)", Tokens[TokenPointer]);
    }

    private Node If_stmt()
    {
        return new FailNode("an if statement (not implemented yet)", Tokens[TokenPointer]);
    }

    private Node Return_stmt()
    {
        return new FailNode("a return statement (not implemented yet)", Tokens[TokenPointer]);
    }
}







