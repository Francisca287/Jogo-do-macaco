using Godot;

// A banana: flutua para cima e para baixo, abana, e muda de sítio
// quando é apanhada ou se ninguém a apanhar durante algum tempo.
public partial class Moeda : Area2D
{
    private const float TempoAteMudar = 7f;   // segundos até a banana fugir para outro sítio

    private Sprite2D _imagem;
    private Vector2 _escalaOriginal;
    private float _tempo;
    private float _tempoNoSitio;

    public override void _Ready()
    {
        AreaEntered += AoEntrarArea;
        _imagem = GetNode<Sprite2D>("Golden");
        _escalaOriginal = _imagem.Scale;
        _tempo = (float)GD.RandRange(0, 10);
        Aparecer();
    }

    public override void _Process(double delta)
    {
        _tempo += (float)delta;
        _tempoNoSitio += (float)delta;

        // Flutua e abana como se estivesse a dançar.
        _imagem.Position = new Vector2(0, Mathf.Sin(_tempo * 3.0f) * 10f);
        _imagem.Rotation = Mathf.Sin(_tempo * 2.2f) * 0.18f;

        // Se ninguém a apanhar, muda de sítio.
        var main = GetParent<Main>();
        if (_tempoNoSitio > TempoAteMudar && (main == null || !main.JogoTerminado))
            MudarDeSitio();
    }

    private void AoEntrarArea(Area2D area)
    {
        if (area.Name != "Player")
            return;

        Main main = GetParent<Main>();
        if (main == null || main.JogoTerminado)
            return;

        main.AdicionarPontos(1);
        MudarDeSitio();
    }

    private void MudarDeSitio()
    {
        Vector2 tamanhoEcra = GetViewportRect().Size;
        // Fica longe das bordas e do texto dos pontos (canto de cima à esquerda).
        Position = new Vector2(
            (float)GD.RandRange(100, tamanhoEcra.X - 100),
            (float)GD.RandRange(130, tamanhoEcra.Y - 100)
        );
        Aparecer();
    }

    // Pequena animação: a banana "salta" para fora ao aparecer.
    private void Aparecer()
    {
        _tempoNoSitio = 0;
        _imagem.Scale = Vector2.Zero;
        CreateTween().TweenProperty(_imagem, "scale", _escalaOriginal, 0.35)
            .SetTrans(Tween.TransitionType.Back)
            .SetEase(Tween.EaseType.Out);
    }
}
