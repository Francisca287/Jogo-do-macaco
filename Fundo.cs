using System.Collections.Generic;
using Godot;

// Fundo da selva em camadas (efeito de profundidade / "parallax").
// As camadas de trás andam devagar e as da frente mais depressa quando a câmara anda.
// As imagens foram desenhadas para um ecrã de 1920x1080 e são ajustadas à altura da janela.
public partial class Fundo : Node2D
{
    private const string Pasta = "res://assets/fundo/";
    private const float AlturaDesenho = 1080f;

    // Posição X da câmara do jogo (o Main atualiza isto em cada frame).
    public float Deslocamento = 0f;

    private class Camada
    {
        public float Fator;          // 0 = parada, 1 = anda tanto como o chão
        public float LarguraTile;    // largura da imagem que se repete (em pixels do desenho)
        public System.Func<Node2D> Criar;
        public readonly List<Node2D> Copias = new();
        public Node2D Raiz;
    }

    private readonly List<Camada> _camadas = new();
    private Sprite2D _ceu;
    private readonly List<Sprite2D> _nuvens = new();
    private readonly List<float> _velocidadeNuvens = new();
    private Node2D _raizNuvens;
    private float _escala = 1f;
    private Vector2 _tamanhoEcra;

    private const string ShaderAgua = @"
shader_type canvas_item;
uniform float velocidade = 0.8;
void fragment() {
    vec4 c = texture(TEXTURE, vec2(UV.x, UV.y - TIME * velocidade));
    c.a *= smoothstep(0.0, 0.04, UV.y);
    COLOR = c;
}";

    public override void _Ready()
    {
        // Céu com sol e montanhas (não se mexe).
        _ceu = new Sprite2D { Texture = GD.Load<Texture2D>(Pasta + "ceu.png"), Centered = false };
        AddChild(_ceu);

        // Nuvens
        _raizNuvens = new Node2D();
        AddChild(_raizNuvens);
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        for (int i = 0; i < 4; i++)
        {
            var nuvem = new Sprite2D { Texture = GD.Load<Texture2D>(Pasta + $"nuvem_{i % 3}.png"), Centered = false };
            float e = rng.RandfRange(0.6f, 1.0f);
            nuvem.Scale = new Vector2(e, e);
            nuvem.Position = new Vector2(i * 560 + rng.RandfRange(-80, 80), rng.RandfRange(30, 220));
            _raizNuvens.AddChild(nuvem);
            _nuvens.Add(nuvem);
            _velocidadeNuvens.Add(rng.RandfRange(8, 18));
        }

        // Camadas que se repetem (de trás para a frente)
        AdicionarCamada(0.12f, 1920, () => ImagemSimples("selva_longe.png"));
        AdicionarCamada(0.25f, 3840, CriarCascata);
        AdicionarCamada(0.5f, 1920, () => ImagemSimples("arvores.png"));

        Ajustar(GetViewportRect().Size);
    }

    public override void _Process(double delta)
    {
        var tamanho = GetViewportRect().Size;
        if (tamanho != _tamanhoEcra)
            Ajustar(tamanho);

        // Camadas: cada uma anda conforme o seu fator e repete-se sem fim.
        foreach (var c in _camadas)
        {
            float largura = c.LarguraTile * _escala;
            float desloc = -Mathf.PosMod(Deslocamento * c.Fator, largura);
            for (int i = 0; i < c.Copias.Count; i++)
                c.Copias[i].Position = new Vector2(desloc + i * largura, 0);
        }

        // Nuvens: andam sozinhas devagar.
        float larguraVisivel = _tamanhoEcra.X / _escala;
        for (int i = 0; i < _nuvens.Count; i++)
        {
            var n = _nuvens[i];
            n.Position += Vector2.Left * _velocidadeNuvens[i] * (float)delta;
            float larg = n.Texture.GetWidth() * n.Scale.X;
            if (n.Position.X < -larg)
                n.Position = new Vector2(larguraVisivel + 20, (float)GD.RandRange(30, 220));
        }
    }

    private void AdicionarCamada(float fator, float larguraTile, System.Func<Node2D> criar)
    {
        var camada = new Camada { Fator = fator, LarguraTile = larguraTile, Criar = criar, Raiz = new Node2D() };
        AddChild(camada.Raiz);
        _camadas.Add(camada);
    }

    // Ajusta tudo à altura da janela e cria cópias suficientes para cobrir a largura.
    private void Ajustar(Vector2 tamanho)
    {
        _tamanhoEcra = tamanho;
        _escala = tamanho.Y / AlturaDesenho;

        float escalaCeu = Mathf.Max(tamanho.X / 1920f, tamanho.Y / AlturaDesenho);
        _ceu.Scale = new Vector2(escalaCeu, escalaCeu);
        _raizNuvens.Scale = new Vector2(_escala, _escala);

        foreach (var c in _camadas)
        {
            int precisas = Mathf.CeilToInt(tamanho.X / (c.LarguraTile * _escala)) + 1;
            while (c.Copias.Count < precisas)
            {
                var copia = c.Criar();
                c.Raiz.AddChild(copia);
                c.Copias.Add(copia);
            }
            foreach (var copia in c.Copias)
                copia.Scale = new Vector2(_escala, _escala);
        }
    }

    private static Node2D ImagemSimples(string ficheiro)
    {
        var no = new Node2D();
        no.AddChild(new Sprite2D { Texture = GD.Load<Texture2D>(Pasta + ficheiro), Centered = false });
        return no;
    }

    // Falésia com a cascata animada, a espuma e os salpicos.
    private Node2D CriarCascata()
    {
        var no = new Node2D();
        no.AddChild(new Sprite2D { Texture = GD.Load<Texture2D>(Pasta + "cascata_tile.png"), Centered = false });

        const float centro = 1920f;
        var agua = new Sprite2D
        {
            Texture = GD.Load<Texture2D>(Pasta + "agua.png"),
            Centered = false,
            Position = new Vector2(centro - 80, 268),
            TextureRepeat = TextureRepeatEnum.Enabled,
            Material = new ShaderMaterial { Shader = new Shader { Code = ShaderAgua } }
        };
        no.AddChild(agua);

        var espuma = new Sprite2D
        {
            Texture = GD.Load<Texture2D>(Pasta + "espuma.png"),
            Position = new Vector2(centro, 790)
        };
        no.AddChild(espuma);
        var tween = espuma.CreateTween().SetLoops();
        tween.TweenProperty(espuma, "scale", new Vector2(1.08f, 1.12f), 0.6).SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(espuma, "scale", Vector2.One, 0.6).SetTrans(Tween.TransitionType.Sine);

        no.AddChild(new CpuParticles2D
        {
            Position = new Vector2(centro, 775),
            Amount = 40,
            Lifetime = 0.9,
            Preprocess = 1.0,
            LocalCoords = true,
            Texture = GD.Load<Texture2D>(Pasta + "bolha.png"),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(70, 6),
            Direction = Vector2.Up,
            Spread = 50,
            Gravity = new Vector2(0, 450),
            InitialVelocityMin = 120,
            InitialVelocityMax = 220,
            ScaleAmountMin = 0.25f,
            ScaleAmountMax = 0.7f,
            ColorRamp = new Gradient
            {
                Offsets = new float[] { 0f, 0.7f, 1f },
                Colors = new Color[] { new Color(1, 1, 1, 0.9f), new Color(1, 1, 1, 0.7f), new Color(1, 1, 1, 0) }
            }
        });
        return no;
    }
}
