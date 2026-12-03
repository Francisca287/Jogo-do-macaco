using System;
using Godot;

// O macaco: anda com as setas e salta com ESPAÇO ou seta para cima.
// A cada 2 bananas engorda um bocadinho (e fica um pouco mais lento!).
// As animações estão no nó "Animacao" (AnimatedSprite2D) dentro da cena main.tscn.
public partial class Macaco : CharacterBody2D
{
    public const float Velocidade = 330f;
    private const float Aceleracao = 2400f;
    private const float Travagem = 2800f;
    private const float Gravidade = 1900f;
    private const float ForcaSalto = -760f;        // chega para subir 2 caixotes de uma vez
    private const float TempoCoiote = 0.1f;        // ainda podes saltar logo depois de sair de um caixote
    private const float TempoMemoriaSalto = 0.12f; // se carregares um pouco antes de tocar no chão, salta na mesma

    // Gordura
    public const int GorduraMaxima = 6;
    public const int NivelCansado = 3;             // a partir daqui fica com a língua de fora
    private const float LentidaoPorNivel = 7f;     // perde 7 de velocidade por cada nível de gordura
    public int Gordura { get; private set; } = 0;
    public float VelocidadeAtual => Velocidade - Gordura * LentidaoPorNivel;
    public bool Cansado => Gordura >= NivelCansado;

    public bool Controlavel = true;
    public event Action Saltou;

    private AnimatedSprite2D _anim;
    private SpriteFrames _framesCansado;
    private CpuParticles2D _suor;
    private Vector2 _escalaCorpo = Vector2.One;
    private float _tempoNoAr;
    private float _memoriaSalto;

    public override void _Ready()
    {
        CollisionLayer = 2;
        CollisionMask = 1;
        FloorSnapLength = 8;
        _anim = GetNode<AnimatedSprite2D>("Animacao");
        _anim.Play("parado");
        _framesCansado = CriarFramesCansado(_anim.SpriteFrames);

        // Gotas de suor (só aparecem quando está cansado).
        _suor = new CpuParticles2D
        {
            Name = "Suor",
            Position = new Vector2(0, -60),
            Emitting = false,
            Amount = 6,
            Lifetime = 0.7,
            LocalCoords = false,
            Texture = GD.Load<Texture2D>("res://assets/fundo/bolha.png"),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(22, 4),
            Direction = Vector2.Up,
            Spread = 70,
            Gravity = new Vector2(0, 500),
            InitialVelocityMin = 80,
            InitialVelocityMax = 150,
            ScaleAmountMin = 0.18f,
            ScaleAmountMax = 0.32f,
            Color = new Color("8fd3ff")
        };
        AddChild(_suor);
    }

    // Cria as mesmas animações, mas com o desenho do macaco gordo e cansado.
    private static SpriteFrames CriarFramesCansado(SpriteFrames normais)
    {
        var folha = GD.Load<Texture2D>("res://assets/personagens/macaco_gordo_folha.png");
        var frames = new SpriteFrames();
        frames.RemoveAnimation("default");
        foreach (string nome in normais.GetAnimationNames())
        {
            frames.AddAnimation(nome);
            // parado: arfa mais depressa (a língua abana)
            frames.SetAnimationSpeed(nome, nome == "parado" ? 6 : normais.GetAnimationSpeed(nome));
            frames.SetAnimationLoop(nome, normais.GetAnimationLoop(nome));
            for (int i = 0; i < normais.GetFrameCount(nome); i++)
            {
                var original = normais.GetFrameTexture(nome, i) as AtlasTexture;
                if (original != null)
                    frames.AddFrame(nome, new AtlasTexture { Atlas = folha, Region = original.Region });
            }
        }
        return frames;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Vector2 v = Velocity;

        // Gravidade
        if (!IsOnFloor())
        {
            v.Y += Gravidade * dt;
            _tempoNoAr += dt;
        }
        else
        {
            _tempoNoAr = 0;
        }

        if (Controlavel)
        {
            // Andar
            float direcao = Input.GetAxis("ui_left", "ui_right");
            if (direcao != 0)
                v.X = Mathf.MoveToward(v.X, direcao * VelocidadeAtual, Aceleracao * dt);
            else
                v.X = Mathf.MoveToward(v.X, 0, Travagem * dt);

            // Saltar
            if (Input.IsActionJustPressed("ui_accept") || Input.IsActionJustPressed("ui_up"))
                _memoriaSalto = TempoMemoriaSalto;
            else
                _memoriaSalto -= dt;

            if (_memoriaSalto > 0 && _tempoNoAr < TempoCoiote)
            {
                v.Y = ForcaSalto;
                _memoriaSalto = 0;
                _tempoNoAr = TempoCoiote; // não deixa saltar duas vezes
                Saltou?.Invoke();
            }

            // Se largares a tecla a meio do salto, o salto fica mais baixo.
            bool aSegurar = Input.IsActionPressed("ui_accept") || Input.IsActionPressed("ui_up");
            if (!aSegurar && v.Y < -250)
                v.Y = -250;
        }
        else
        {
            v.X = Mathf.MoveToward(v.X, 0, Travagem * dt);
        }

        Velocity = v;
        MoveAndSlide();
        AtualizarAnimacao();
    }

    private void AtualizarAnimacao()
    {
        // Os pés do desenho ficam sempre no fundo da cápsula, mesmo quando engorda.
        _anim.Position = new Vector2(_anim.FlipH ? 4 : -4, 42 - 60 * _anim.Scale.Y);

        if (!Controlavel)
            return;

        if (Velocity.X < -5) _anim.FlipH = true;
        else if (Velocity.X > 5) _anim.FlipH = false;

        if (!IsOnFloor())
            _anim.Play(Velocity.Y < 0 ? "saltar" : "cair");
        else if (Mathf.Abs(Velocity.X) > 20)
            _anim.Play("correr");
        else
            _anim.Play("parado");
    }

    // Fica mais gordo (com um "boing"). Devolve true se engordou mesmo.
    public bool Engordar()
    {
        if (Gordura >= GorduraMaxima)
            return false;

        Gordura++;
        // Fica cada vez mais largo (no máximo quase o dobro!).
        _escalaCorpo = new Vector2(1f + 0.15f * Gordura, 1f + 0.04f * Gordura);
        _anim.SpeedScale = 1f - 0.06f * Gordura; // as pernas mexem-se mais devagar

        // Muito gordo: troca para o desenho cansado, com a língua de fora e a suar.
        if (Cansado && _anim.SpriteFrames != _framesCansado)
        {
            string animacao = _anim.Animation;
            _anim.SpriteFrames = _framesCansado;
            _anim.Play(animacao);
            _suor.Emitting = true;
        }
        var t = CreateTween();
        t.TweenProperty(_anim, "scale", _escalaCorpo * new Vector2(1.15f, 0.85f), 0.1);
        t.TweenProperty(_anim, "scale", _escalaCorpo * new Vector2(0.92f, 1.08f), 0.1);
        t.TweenProperty(_anim, "scale", _escalaCorpo, 0.15).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        return true;
    }

    // Chamado pelo Main quando o caçador o apanha.
    public void FicarApanhado()
    {
        Controlavel = false;
        _suor.Emitting = false;
        _anim.FlipH = false;
        _anim.Play("apanhado");
    }

    // Pequeno salto para trás quando se pica numa liana.
    public void Picar()
    {
        Controlavel = false;
        Velocity = new Vector2(-180, -520);
        _anim.Play("apanhado");
    }
}
