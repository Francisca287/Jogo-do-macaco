using Godot;

public partial class Main : Node2D
{
    public override void _Ready()
    {
        string mensagem = "O meu primeiro programa em Godot com C#!";
        GD.Print(mensagem);
    }
}
