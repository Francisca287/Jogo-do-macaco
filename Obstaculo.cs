using Godot;

// Uma liana que atravessa o ecrã da direita para a esquerda.
// Se tocar no macaco (Player), o jogo acaba.
public partial class Obstaculo : Area2D
{
    public float Velocidade = 250f;
    private Main _main;

    public override void _Ready()
    {
        _main = GetParent<Main>();
        AreaEntered += AoEntrarArea;
    }

    public override void _Process(double delta)
    {
        if (_main == null || _main.JogoTerminado)
            return;

        Position += Vector2.Left * Velocidade * (float)delta;

        // Quando sai do ecrã pela esquerda, é apagada.
        if (Position.X < -200)
            QueueFree();
    }

    private void AoEntrarArea(Area2D area)
    {
        if (area.Name == "Player")
            _main?.GameOver();
    }
}
