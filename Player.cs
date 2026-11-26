using Godot;

public partial class Player : Area2D
{
    [Export]
    public float Speed = 300;

    private Main _main;

    public override void _Ready()
    {
        _main = GetParent<Main>();
    }

    public override void _Process(double delta)
    {
        // Depois do Game Over o macaco deixa de se mexer.
        if (_main != null && _main.JogoTerminado)
            return;

        Vector2 direction = Vector2.Zero;

        if (Input.IsActionPressed("ui_right"))
            direction.X += 1;

        if (Input.IsActionPressed("ui_left"))
            direction.X -= 1;

        if (Input.IsActionPressed("ui_down"))
            direction.Y += 1;

        if (Input.IsActionPressed("ui_up"))
            direction.Y -= 1;

        Position += direction.Normalized() * Speed * (float)delta;

        // Não deixa o macaco sair do ecrã.
        Vector2 tamanhoEcra = GetViewportRect().Size;
        Position = new Vector2(
            Mathf.Clamp(Position.X, 50, tamanhoEcra.X - 50),
            Mathf.Clamp(Position.Y, 50, tamanhoEcra.Y - 50)
        );
    }
}
