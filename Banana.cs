using Godot;

// Uma banana para apanhar. Flutua e abana. Quando o macaco lhe toca, avisa o Main.
// Pode estar posta à mão na cena (com um filho "Imagem") ou ser criada pelo código.
public partial class Banana : Area2D
{
    private Sprite2D _imagem;
    private bool _apanhada;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = 2;

        _imagem = GetNodeOrNull<Sprite2D>("Imagem");
        if (_imagem == null)
        {
            _imagem = new Sprite2D { Name = "Imagem", Texture = GD.Load<Texture2D>("res://assets/mundo/banana.png") };
            AddChild(_imagem);
        }
        if (GetNodeOrNull<CollisionShape2D>("Colisao") == null)
            AddChild(new CollisionShape2D { Name = "Colisao", Shape = new CircleShape2D { Radius = 24 } });

        // Flutua para cima e para baixo.
        var flutuar = _imagem.CreateTween().SetLoops();
        flutuar.TweenProperty(_imagem, "position:y", -8f, 0.6).SetTrans(Tween.TransitionType.Sine)
            .SetDelay(GD.RandRange(0.0, 0.6));
        flutuar.TweenProperty(_imagem, "position:y", 8f, 0.6).SetTrans(Tween.TransitionType.Sine);

        BodyEntered += AoTocar;
    }

    private void AoTocar(Node2D corpo)
    {
        if (_apanhada || corpo is not Macaco)
            return;

        var main = GetTree().CurrentScene as Main;
        if (main == null || main.JogoTerminado)
            return;

        _apanhada = true;
        main.BananaApanhada(this);

        // Pequena animação a desaparecer.
        var t = CreateTween().SetParallel();
        t.TweenProperty(_imagem, "scale", new Vector2(1.6f, 1.6f), 0.2);
        t.TweenProperty(_imagem, "modulate:a", 0f, 0.2);
        t.Chain().TweenCallback(Callable.From(QueueFree));
    }
}
