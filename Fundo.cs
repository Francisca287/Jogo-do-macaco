using System.Collections.Generic;
using Godot;

// Fundo animado da selva em estilo cartoon.
// Tudo é desenhado numa "cena" de 1920x1080 que depois é ajustada ao tamanho da janela.
// Camadas (de trás para a frente): céu, nuvens, falésia, água da cascata, lago,
// espuma e salpicos, arbustos, chão, folhas grandes nos cantos e folhas a cair.
public partial class Fundo : Node2D
{
    private const string Pasta = "res://assets/fundo/";
    private const float Largura = 1920f;
    private const float Altura = 1080f;

    private Node2D _cena;
    private Vector2 _tamanhoEcra;
    private readonly List<Sprite2D> _nuvens = new();
    private readonly List<float> _velocidadeNuvens = new();

    // ---------- Shaders (pequenos programas que animam as imagens) ----------

    // Faz a textura da água deslizar para baixo, sem parar.
    private const string ShaderAgua = @"
shader_type canvas_item;
uniform float velocidade = 0.8;
void fragment() {
    vec4 c = texture(TEXTURE, vec2(UV.x, UV.y - TIME * velocidade));
    // a água fica um pouco transparente no topo para se misturar com a falésia
    c.a *= smoothstep(0.0, 0.04, UV.y);
    COLOR = c;
}";

    // Pequenas ondas no lago.
    private const string ShaderLago = @"
shader_type canvas_item;
void fragment() {
    vec2 uv = UV;
    uv.x += sin(UV.y * 300.0 + TIME * 2.0) * 0.0015;
    COLOR = texture(TEXTURE, uv);
}";

    // Faz as plantas abanar com o vento.
    private const string ShaderVento = @"
shader_type canvas_item;
uniform vec2 pivot = vec2(0.5, 1.0);
uniform vec2 direcao = vec2(1.0, 0.0);
uniform float forca = 8.0;
uniform float velocidade = 1.0;
uniform float fase = 0.0;
void vertex() {
    float w = distance(UV, pivot);
    VERTEX += direcao * sin(TIME * velocidade + fase) * forca * w;
}";

    public override void _Ready()
    {
        _cena = new Node2D { Name = "Cena" };
        AddChild(_cena);

        // 1. Céu (com sol e montanhas ao longe)
        AdicionarImagem("ceu.png");

        // 2. Nuvens a passar devagar
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        for (int i = 0; i < 4; i++)
        {
            var nuvem = AdicionarImagem($"nuvem_{i % 3}.png");
            float escala = rng.RandfRange(0.6f, 1.0f);
            nuvem.Scale = new Vector2(escala, escala);
            nuvem.Position = new Vector2(i * 520 + rng.RandfRange(-80, 80), rng.RandfRange(30, 200));
            _nuvens.Add(nuvem);
            _velocidadeNuvens.Add(rng.RandfRange(10, 22));
        }

        // 3. Falésia com a selva do fundo
        AdicionarImagem("falesia.png");

        // 4. Água da cascata a cair
        var agua = AdicionarImagem("agua.png");
        agua.Position = new Vector2(880, 268);
        agua.TextureRepeat = TextureRepeatEnum.Enabled;
        agua.Material = CriarMaterial(ShaderAgua);

        // 5. Lago com ondinhas
        var lago = AdicionarImagem("lago.png");
        lago.Material = CriarMaterial(ShaderLago);

        // 6. Espuma na base da cascata, a "respirar"
        var espuma = AdicionarImagem("espuma.png");
        espuma.Centered = true;
        espuma.Position = new Vector2(960, 790);
        var tweenEspuma = CreateTween().SetLoops();
        tweenEspuma.TweenProperty(espuma, "scale", new Vector2(1.08f, 1.12f), 0.6)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tweenEspuma.TweenProperty(espuma, "scale", Vector2.One, 0.6)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        // 7. Salpicos de água
        _cena.AddChild(CriarSalpicos());

        // 8. Arbustos à volta do lago (abanam um pouco)
        var arbustos = AdicionarImagem("arbustos.png");
        arbustos.Material = CriarMaterialVento(new Vector2(0.5f, 1.0f), new Vector2(1, 0), 5f, 1.3f, 0f);

        // 9. Chão com relva e flores
        AdicionarImagem("chao.png");

        // 10. Folhas grandes nos cantos (abanam ao vento)
        var folhasEsq = AdicionarImagem("folhas_esquerda.png");
        folhasEsq.Material = CriarMaterialVento(new Vector2(0f, 0.5f), new Vector2(0.4f, 1f), 14f, 1.1f, 0f);

        var folhasDir = AdicionarImagem("folhas_direita.png");
        folhasDir.Position = new Vector2(Largura - folhasDir.Texture.GetWidth(), 0);
        folhasDir.Material = CriarMaterialVento(new Vector2(1f, 0.5f), new Vector2(-0.4f, 1f), 14f, 1.0f, 1.7f);

        // 11. Folhas a cair
        _cena.AddChild(CriarFolhasACair());

        Ajustar(GetViewportRect().Size);
    }

    public override void _Process(double delta)
    {
        var tamanhoAtual = GetViewportRect().Size;
        if (tamanhoAtual != _tamanhoEcra)
            Ajustar(tamanhoAtual);

        // Move as nuvens para a esquerda; quando saem, voltam a entrar pela direita.
        for (int i = 0; i < _nuvens.Count; i++)
        {
            var nuvem = _nuvens[i];
            nuvem.Position += Vector2.Left * _velocidadeNuvens[i] * (float)delta;
            float largura = nuvem.Texture.GetWidth() * nuvem.Scale.X;
            if (nuvem.Position.X < -largura)
                nuvem.Position = new Vector2(Largura + 20, (float)GD.RandRange(30, 200));
        }
    }

    // Aumenta a cena até cobrir a janela toda, sem a deformar.
    private void Ajustar(Vector2 tamanhoEcra)
    {
        _tamanhoEcra = tamanhoEcra;
        float escala = Mathf.Max(tamanhoEcra.X / Largura, tamanhoEcra.Y / Altura);
        _cena.Scale = new Vector2(escala, escala);
        _cena.Position = (tamanhoEcra - new Vector2(Largura, Altura) * escala) / 2.0f;
    }

    private Sprite2D AdicionarImagem(string ficheiro)
    {
        var sprite = new Sprite2D
        {
            Texture = GD.Load<Texture2D>(Pasta + ficheiro),
            Centered = false
        };
        _cena.AddChild(sprite);
        return sprite;
    }

    private static ShaderMaterial CriarMaterial(string codigo)
    {
        return new ShaderMaterial { Shader = new Shader { Code = codigo } };
    }

    private static ShaderMaterial CriarMaterialVento(Vector2 pivot, Vector2 direcao, float forca, float velocidade, float fase)
    {
        var material = CriarMaterial(ShaderVento);
        material.SetShaderParameter("pivot", pivot);
        material.SetShaderParameter("direcao", direcao);
        material.SetShaderParameter("forca", forca);
        material.SetShaderParameter("velocidade", velocidade);
        material.SetShaderParameter("fase", fase);
        return material;
    }

    private CpuParticles2D CriarSalpicos()
    {
        return new CpuParticles2D
        {
            Name = "Salpicos",
            Position = new Vector2(960, 775),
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
        };
    }

    private CpuParticles2D CriarFolhasACair()
    {
        return new CpuParticles2D
        {
            Name = "FolhasACair",
            Position = new Vector2(Largura / 2, -40),
            Amount = 8,
            Lifetime = 14,
            Preprocess = 14,
            LocalCoords = true,
            Texture = GD.Load<Texture2D>(Pasta + "folha_pequena.png"),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(Largura / 2, 10),
            Direction = new Vector2(-0.3f, 1),
            Spread = 25,
            Gravity = new Vector2(-6, 18),
            InitialVelocityMin = 30,
            InitialVelocityMax = 60,
            AngularVelocityMin = -90,
            AngularVelocityMax = 90,
            AngleMin = 0,
            AngleMax = 360,
            ScaleAmountMin = 0.7f,
            ScaleAmountMax = 1.1f
        };
    }
}
