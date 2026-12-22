namespace Parser;

public class Node
{
    public string Data { get; set; }
    public List<Node> children;
    public Node(string data, Node child)
    {
        Data = data;
        children = new();
        children.Add(child);
    }
}

public class ProgramNode : Node
{
    public ProgramNode(string data, Node child) : base(data, child) {}
}

public 
