using System.ComponentModel.Design.Serialization;

namespace Parser;

// The other half of MinipythonParser (see Parser.cs): turns the CST that Parse() builds into an AST.
public partial class MinipythonParser
{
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

        Drop(root); // in plaace
        Collapse(root); // in place

        if(root.Children.Count == 1) // a little lazy but its ok
        {
            root = root.Children[0];
        }

        root = Hoist(root); 

        // TODO: hoist

        return root;
    }

    private Node Hoist(Node currNode) 
    {
        // starting at root, look beneath you; if there is an operation, pull up into yourself.
        // return either yourself or your child. 

        // if it is a node that should be hoisted, set returnNode, set all of your children to recursions of themsleves, 

        Node returnNode = currNode;

        // returnNode logic

        // need to return operations, like +,-,*,=,/ upwards
        // list of binary operations: 

        if(currNode is AssignmentNode)
        {
            List<Node> children = currNode.Children.Where(n => n != currNode.Children[1]).ToList();
            returnNode = currNode.Children[1];
            returnNode.Children.AddRange(children);
            
        }
        else if(currNode is TermNode)
        {
            List<Node> children = currNode.Children.Where(n => n != currNode.Children[1]).ToList();
            returnNode = currNode.Children[1];
            returnNode.Children.AddRange(children);
        }
        // more else ifs for more hoisting -> more support

        for(int i = 0; i < returnNode.Children.Count; i++)
        {
            returnNode.Children[i] = Hoist(returnNode.Children[i]);
        }

        return returnNode;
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



    

    // --------------------------------- reimplementation of oracle.py's ToSExpression method --------------------------

    // Writes a tree as an S-expression
    // A = 2 * x is (= A (* 2 x))
    public string ToSExpression(Node? node = null)
    {
        if(node == null)
        {
            node = root;
        }
        if(node is ProgramNode)
        {
            return string.Join("\n", node.Children.Select(ToSExpression));
        }

        if(node is TokenNode && node.Children.Count == 0)
        {
            return node.Value == "pass" ? "(pass)" : node.Value;
        }

        string children = string.Join(" ", node.Children.Select(ToSExpression));

        if(node is ArgumentsNode)
        {
            return children; // (call f x y), not (call f (arguments x y))
        }
        if(node is WhileStmtNode or ReturnStmtNode)
        {
            return $"({children})"; // the first child is already the word "while" or "return"
        }

        string name = node switch
        {
            TokenNode => node.Value,  // a hoisted operator: "+", "=", ...
            CallNode => "call",
            NegationNode => "neg",
            BlockNode => "block",
            _ => node.GetType().Name  // SumNode, ...: this node hasn't been hoisted yet
        };
        return $"({name} {children})";
    }
}
