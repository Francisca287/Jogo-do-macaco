using Godot;

// ===================================================================================
//  FUGA NA SELVA
//  O macaco corre pela selva, salta lianas com espinhos, sobe caixotes e apanha
//  bananas. Atrás dele vem um caçador com uma rede: se o macaco parar, é apanhado!
// ===================================================================================
public partial class Main : Node2D
{
    // ---- Números do jogo (muda-os para afinar a dificuldade) ----
    private const float ChaoY = 560f;          // altura do chão
    private const float Caixa = 64f;           // tamanho de um caixote
    private const float AtrasoCacador = 0.8f;  // segundos até o caçador começar a correr

    // Usados também pelos scripts antigos (Player.cs, Moeda.cs, Obstaculo.cs).
    public int Pontos = 0;                     // bananas apanhadas
    public bool JogoTerminado { get; private set; } = false;

    private Macaco macaco;
    private Cacador cacador;
    private Camera2D camara;
    private Fundo fundo;
    private Node2D nivel;
    private Sprite2D chaoVisual;
    private RandomNumberGenerator rng = new();

    private Texture2D texCaixote, texLiana, texBanana;
    private AudioStreamPlayer musica, somSalto, somBanana, somApanhado, somPicar;
    private AudioStream[] sonsMacaco;
    private AudioStream somCansado;

    private Label lblBananas, lblMetros;
    private ShaderMaterial perigoMaterial;

    private float proximoX = 700f;    // onde começa a próxima parte do nível
    private int seccoes = 0;
    private float inicioX, maiorX;
    private float tempo;
    private bool podeRecomecar = false;

    private const string FicheiroRecorde = "user://recorde_metros.txt";

    // ----------------------------------------------------------------- INÍCIO
    public override void _Ready()
    {
        rng.Randomize();
        texCaixote = GD.Load<Texture2D>("res://assets/mundo/caixote.png");
        texLiana = GD.Load<Texture2D>("res://assets/mundo/liana_chao.png");
        texBanana = GD.Load<Texture2D>("res://assets/mundo/banana.png");

        // Fundo (fica sempre atrás de tudo, numa camada própria).
        var camadaFundo = new CanvasLayer { Name = "CamadaFundo", Layer = -10 };
        AddChild(camadaFundo);
        fundo = new Fundo { Name = "Fundo" };
        camadaFundo.AddChild(fundo);

        // Nós que estão na cena main.tscn (vês-os no editor antes de carregar em Play).
        // (procura-os mesmo que tenham sido arrastados para dentro de outro nó)
        chaoVisual = Encontrar<Sprite2D>("Relva");
        cacador = Encontrar<Cacador>("Cacador");
        nivel = Encontrar<Node2D>("Nivel");
        macaco = Encontrar<Macaco>("Macaco");
        camara = Encontrar<Camera2D>("Camara");
        inicioX = maiorX = macaco.Position.X;

        camara.MakeCurrent();
        AtualizarCamara(1f);

        // Sons e música
        musica = CriarSom("res://assets/musica_selva.ogg", -6);
        if (musica.Stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        musica.Play();
        somSalto = CriarSom("res://assets/sons/macaco_1.wav", -6);
        sonsMacaco = new[]
        {
            GD.Load<AudioStream>("res://assets/sons/macaco_1.wav"),
            GD.Load<AudioStream>("res://assets/sons/macaco_2.wav"),
            GD.Load<AudioStream>("res://assets/sons/macaco_3.wav")
        };
        somCansado = GD.Load<AudioStream>("res://assets/sons/macaco_cansado.wav");
        somBanana = CriarSom("res://assets/sons/banana.wav", -6);
        somApanhado = CriarSom("res://assets/sons/apanhado.wav", -4);
        somPicar = CriarSom("res://assets/sons/picar.wav", -6);
        macaco.Saltou += SomDoSalto;

        CriarInterface();

        // O caçador começa a correr depois de uns segundos.
        GetTree().CreateTimer(AtrasoCacador).Timeout += () =>
        {
            if (IsInstanceValid(cacador) && !JogoTerminado)
                cacador.Ativo = true;
        };
    }

    // ----------------------------------------------------------------- CADA FRAME
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        tempo += dt;
        AtualizarCamara(dt);

        Vector2 ecra = GetViewportRect().Size;
        float esquerda = camara.GlobalPosition.X - ecra.X / 2;

        // Nível: cria mais à frente e apaga o que já ficou para trás.
        while (proximoX < esquerda + ecra.X + 800)
            GerarSeccao();
        foreach (Node filho in nivel.GetChildren())
            if (filho is Node2D n && n.GlobalPosition.X < esquerda - 400)
                n.QueueFree();

        // Chão acompanha a câmara.
        float inicioChao = Mathf.Floor(esquerda / 256f) * 256f - 256f;
        chaoVisual.Position = new Vector2(inicioChao, ChaoY - 24);
        chaoVisual.RegionRect = new Rect2(0, 0, ecra.X + 768, 220);

        fundo.Deslocamento = camara.GlobalPosition.X;

        if (JogoTerminado)
            return;

        // O macaco não pode sair pela esquerda do ecrã.
        if (macaco.Position.X < esquerda + 25)
            macaco.Position = new Vector2(esquerda + 25, macaco.Position.Y);

        // Metros percorridos
        maiorX = Mathf.Max(maiorX, macaco.Position.X);
        lblMetros.Text = Metros() + " m";

        // Caçador
        if (cacador.Avancar(dt, macaco.Position.X, macaco.VelocidadeAtual))
        {
            FimDoJogo(apanhado: true);
            return;
        }

        // Aviso vermelho na esquerda quando o caçador está perto.
        float distancia = macaco.Position.X - cacador.Position.X - 55;
        float perigo = Mathf.Clamp(1f - distancia / 450f, 0f, 1f);
        perigo *= 0.75f + 0.25f * Mathf.Sin(tempo * 10f);
        perigoMaterial.SetShaderParameter("intensidade", cacador.Ativo ? perigo : 0f);
    }

    private void AtualizarCamara(float dt)
    {
        Vector2 ecra = GetViewportRect().Size;
        float alvoX = Mathf.Max(macaco.Position.X + 160, ecra.X / 2);
        float x = camara.Position.X == 0 ? alvoX : Mathf.Lerp(camara.Position.X, alvoX, 1f - Mathf.Exp(-6f * dt));
        // o chão fica sempre perto do fundo do ecrã
        camara.Position = new Vector2(x, ChaoY + 88 - ecra.Y / 2);
    }

    private int Metros() => Mathf.Max(0, Mathf.FloorToInt((maiorX - inicioX) / 64f));

    public override void _UnhandledInput(InputEvent @event)
    {
        if (JogoTerminado && podeRecomecar && @event.IsActionPressed("ui_accept"))
            Recomecar();
    }

    // ----------------------------------------------------------------- NÍVEL
    // Cada "secção" é um pedaço de nível com um desafio diferente.
    private void GerarSeccao()
    {
        float x = proximoX;
        int tipo = seccoes < 2 ? seccoes : rng.RandiRange(0, 6);
        float largura;

        switch (tipo)
        {
            case 0: // bananas no ar (salta para as apanhar)
                for (int i = 0; i < 3; i++)
                    CriarBanana(x + 150 + i * 70, ChaoY - (i == 1 ? 185 : 150));
                largura = 480;
                break;

            case 1: // uma liana com espinhos para saltar
                CriarLiana(x + 230);
                for (int i = 0; i < 3; i++)
                    CriarBanana(x + 170 + i * 60, ChaoY - (i == 1 ? 190 : 160));
                largura = 520;
                break;

            case 2: // escada de caixotes
                CriarCaixotes(x + 120, 1);
                CriarCaixotes(x + 184, 2);
                CriarCaixotes(x + 248, 3);
                CriarBanana(x + 280, ChaoY - 3 * Caixa - 45);
                CriarBanana(x + 280, ChaoY - 3 * Caixa - 105);
                largura = 560;
                break;

            case 3: // muro de caixotes
                CriarCaixotes(x + 150, 2, 2);
                CriarBanana(x + 214, ChaoY - 2 * Caixa - 45);
                largura = 480;
                break;

            case 4: // caixote, liana, caixote
                CriarCaixotes(x + 100, 1);
                CriarLiana(x + 270);
                CriarCaixotes(x + 400, 1);
                CriarBanana(x + 270, ChaoY - 180);
                largura = 600;
                break;

            case 5: // duas lianas seguidas
                CriarLiana(x + 180);
                CriarLiana(x + 450);
                CriarBanana(x + 180, ChaoY - 170);
                CriarBanana(x + 450, ChaoY - 170);
                largura = 640;
                break;

            default: // caixotes com uma liana em cima do caminho
                CriarCaixotes(x + 120, 1, 3);
                CriarLiana(x + 152 + Caixa, ChaoY - Caixa);
                CriarBanana(x + 152 + Caixa, ChaoY - Caixa - 170);
                largura = 520;
                break;
        }

        proximoX += largura;
        seccoes++;
    }

    // Caixotes: "altura" caixotes de alto e "colunas" de largo. A colisão é um bloco só.
    private void CriarCaixotes(float x, int altura, int colunas = 1)
    {
        float w = colunas * Caixa, h = altura * Caixa;
        var corpo = new StaticBody2D { Position = new Vector2(x + w / 2, ChaoY - h / 2), CollisionLayer = 1 };
        corpo.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(w, h) } });
        for (int c = 0; c < colunas; c++)
            for (int a = 0; a < altura; a++)
                corpo.AddChild(new Sprite2D
                {
                    Texture = texCaixote,
                    Centered = false,
                    Position = new Vector2(-w / 2 + c * Caixa, -h / 2 + a * Caixa)
                });
        nivel.AddChild(corpo);
    }

    private void CriarLiana(float x, float y = ChaoY)
    {
        var liana = new Area2D { Position = new Vector2(x, y), CollisionLayer = 0, CollisionMask = 2 };
        liana.AddChild(new Sprite2D { Texture = texLiana, Centered = false, Position = new Vector2(-40, -71) });
        liana.AddChild(new CollisionShape2D
        {
            Position = new Vector2(0, -24),
            Shape = new RectangleShape2D { Size = new Vector2(46, 44) }
        });
        liana.BodyEntered += corpo =>
        {
            if (corpo is Macaco && !JogoTerminado)
                FimDoJogo(apanhado: false);
        };
        nivel.AddChild(liana);
    }

    private void CriarBanana(float x, float y)
    {
        nivel.AddChild(new Banana { Position = new Vector2(x, y) });
    }

    // Chamado pela Banana quando o macaco a apanha.
    public void BananaApanhada(Banana banana)
    {
        AdicionarPontos(1);
        somBanana.Play();

        // A cada 2 bananas o macaco engorda!
        if (Pontos % 2 == 0 && macaco.Engordar())
        {
            string texto = macaco.Gordura == Macaco.NivelCansado ? "Uff... que cansado!"
                : macaco.Gordura == Macaco.GorduraMaxima ? "GORDÍSSIMO!"
                : macaco.Cansado ? "Uff... uff..." : "Nham! Engordou!";
            TextoFlutuante(macaco.GlobalPosition + new Vector2(0, -100), texto);
        }
    }

    // Texto que sobe e desaparece (ex.: "Nham!").
    private void TextoFlutuante(Vector2 posicao, string texto)
    {
        var label = CriarTexto(texto, 30, new Color("ffd23f"), new Color("3b1d07"), 10);
        label.AddThemeFontOverride("font", FonteDoJogo());
        label.ZIndex = 20;
        AddChild(label);
        label.Position = posicao - new Vector2(label.GetMinimumSize().X / 2, 0);
        var t = label.CreateTween().SetParallel();
        t.TweenProperty(label, "position:y", label.Position.Y - 70, 1.0).SetEase(Tween.EaseType.Out);
        t.TweenProperty(label, "modulate:a", 0f, 1.0).SetDelay(0.4);
        t.Chain().TweenCallback(Callable.From(label.QueueFree));
    }

    public void AdicionarPontos(int pontos)
    {
        if (JogoTerminado)
            return;
        Pontos += pontos;
        if (lblBananas != null)
        {
            lblBananas.Text = Pontos.ToString();
            var t = lblBananas.CreateTween();
            lblBananas.PivotOffset = lblBananas.Size / 2;
            t.TweenProperty(lblBananas, "scale", new Vector2(1.3f, 1.3f), 0.08);
            t.TweenProperty(lblBananas, "scale", Vector2.One, 0.12);
        }
    }

    // ----------------------------------------------------------------- INTERFACE
    private void CriarInterface()
    {
        var camada = new CanvasLayer { Name = "Interface", Layer = 5 };
        AddChild(camada);
        var raiz = new Control { Theme = new Theme { DefaultFont = FonteDoJogo() }, MouseFilter = Control.MouseFilterEnum.Ignore };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        camada.AddChild(raiz);

        // Brilho vermelho na esquerda quando o caçador está perto.
        perigoMaterial = new ShaderMaterial
        {
            Shader = new Shader
            {
                Code = @"
shader_type canvas_item;
uniform float intensidade = 0.0;
void fragment() { COLOR = vec4(0.85, 0.1, 0.05, (1.0 - UV.x) * 0.6 * intensidade); }"
            }
        };
        var perigo = new ColorRect { Material = perigoMaterial, MouseFilter = Control.MouseFilterEnum.Ignore };
        perigo.SetAnchorsPreset(Control.LayoutPreset.LeftWide);
        perigo.OffsetRight = 180;
        raiz.AddChild(perigo);

        // Contadores no canto: bananas e metros.
        var caixa = new HBoxContainer { Position = new Vector2(20, 14) };
        caixa.AddThemeConstantOverride("separation", 10);
        raiz.AddChild(caixa);
        caixa.AddChild(new TextureRect
        {
            Texture = texBanana,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(46, 46)
        });
        lblBananas = CriarTexto("0", 36, new Color("ffe066"), new Color("3b1d07"), 12);
        caixa.AddChild(lblBananas);
        caixa.AddChild(new Control { CustomMinimumSize = new Vector2(24, 0) });
        lblMetros = CriarTexto("0 m", 36, Colors.White, new Color("3b1d07"), 12);
        caixa.AddChild(lblMetros);

        // Mensagem do início.
        var aviso = CriarTexto("Foge do caçador!", 54, new Color("ffd23f"), new Color("3b1d07"), 16);
        aviso.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        aviso.GrowHorizontal = Control.GrowDirection.Both;
        aviso.OffsetTop = 120;
        raiz.AddChild(aviso);
        var ajuda = CriarTexto("Setas para andar  •  ESPAÇO para saltar", 26, Colors.White, new Color("3b1d07"), 10);
        ajuda.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        ajuda.GrowHorizontal = Control.GrowDirection.Both;
        ajuda.OffsetTop = 195;
        raiz.AddChild(ajuda);
        var t = CreateTween();
        t.TweenInterval(3.0);
        t.TweenProperty(aviso, "modulate:a", 0f, 0.6);
        t.Parallel().TweenProperty(ajuda, "modulate:a", 0f, 0.6);
    }

    // ----------------------------------------------------------------- FIM DO JOGO
    // Mantido para os scripts antigos.
    public void GameOver() => FimDoJogo(apanhado: false);

    private void FimDoJogo(bool apanhado)
    {
        if (JogoTerminado)
            return;
        JogoTerminado = true;
        perigoMaterial.SetShaderParameter("intensidade", 0f);

        if (apanhado)
        {
            cacador.Apanhar();
            macaco.FicarApanhado();
            somApanhado.Play();
            // A rede cai em cima do macaco.
            var rede = new Sprite2D
            {
                Texture = GD.Load<Texture2D>("res://assets/personagens/rede.png"),
                Position = macaco.Position + new Vector2(0, -300),
                ZIndex = 5
            };
            AddChild(rede);
            var t = rede.CreateTween();
            t.TweenProperty(rede, "position", macaco.Position + new Vector2(0, 42 - 63), 0.35)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }
        else
        {
            cacador.Parar();
            macaco.Picar();
            somPicar.Play();
        }

        var tm = CreateTween().SetParallel();
        tm.TweenProperty(musica, "pitch_scale", 0.8f, 1.0);
        tm.TweenProperty(musica, "volume_db", -16f, 1.0);

        int metros = Metros();
        int recorde = LerRecorde();
        bool novoRecorde = metros > recorde;
        if (novoRecorde)
        {
            recorde = metros;
            GuardarRecorde(recorde);
        }

        string motivo = apanhado ? "O caçador apanhou-te!" : "Picaste-te numa liana!";
        GetTree().CreateTimer(1.1).Timeout += () =>
        {
            if (IsInstanceValid(this))
                MostrarPlaca(motivo, metros, recorde, novoRecorde);
        };
    }

    // Placa de madeira pendurada em lianas.
    private void MostrarPlaca(string motivo, int metros, int recorde, bool novoRecorde)
    {
        Vector2 ecra = GetViewportRect().Size;
        var camada = new CanvasLayer { Name = "FimDoJogo", Layer = 10 };
        AddChild(camada);
        var raiz = new Control { Theme = new Theme { DefaultFont = FonteDoJogo() } };
        raiz.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        camada.AddChild(raiz);

        var sombra = new ColorRect { Color = new Color(0.02f, 0.12f, 0.05f, 0f) };
        sombra.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        raiz.AddChild(sombra);

        var placa = new Control { Size = new Vector2(760, 640), PivotOffset = new Vector2(380, 0) };
        float escala = Mathf.Min(1f, (ecra.Y - 10) / 640f);
        placa.Scale = new Vector2(escala, escala);
        float destinoY = Mathf.Max(0, (ecra.Y - 640 * escala) / 2 - 30 * escala);
        placa.Position = new Vector2((ecra.X - 760 * escala) / 2, -700);
        raiz.AddChild(placa);
        placa.AddChild(new TextureRect { Texture = GD.Load<Texture2D>("res://assets/placa_fim.png"), Size = new Vector2(760, 640) });

        var coluna = new VBoxContainer
        {
            Position = new Vector2(70, 134),
            Size = new Vector2(620, 448),
            Alignment = BoxContainer.AlignmentMode.Center
        };
        coluna.AddThemeConstantOverride("separation", 6);
        placa.AddChild(coluna);

        coluna.AddChild(CriarTexto("FIM DO JOGO", 72, new Color("ffd23f"), new Color("3b1d07"), 18));
        coluna.AddChild(CriarTexto(motivo, 28, new Color("ffe9c4"), new Color("3b1d07"), 10));

        var linha = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        linha.AddThemeConstantOverride("separation", 12);
        linha.AddChild(new TextureRect
        {
            Texture = texBanana,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(60, 60)
        });
        linha.AddChild(CriarTexto(Pontos.ToString(), 44, Colors.White, new Color("3b1d07"), 12));
        linha.AddChild(new Control { CustomMinimumSize = new Vector2(30, 0) });
        linha.AddChild(CriarTexto(metros + " metros", 44, Colors.White, new Color("3b1d07"), 12));
        coluna.AddChild(linha);

        if (novoRecorde && metros > 0)
            coluna.AddChild(CriarTexto("NOVO RECORDE!", 32, new Color("b6ff6b"), new Color("1b4d1b"), 10));
        else
            coluna.AddChild(CriarTexto("Recorde: " + recorde + " metros", 30, new Color("ffe9c4"), new Color("3b1d07"), 10));

        var botao = new Button
        {
            Text = "Jogar outra vez",
            CustomMinimumSize = new Vector2(340, 76),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        botao.AddThemeFontSizeOverride("font_size", 34);
        foreach (var estado in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" })
            botao.AddThemeColorOverride(estado, Colors.White);
        botao.AddThemeColorOverride("font_outline_color", new Color("1b4d1b"));
        botao.AddThemeConstantOverride("outline_size", 10);
        botao.AddThemeStyleboxOverride("normal", EstiloBotao(new Color("4caf50"), 8));
        botao.AddThemeStyleboxOverride("hover", EstiloBotao(new Color("66c56a"), 8));
        botao.AddThemeStyleboxOverride("focus", EstiloBotao(new Color("66c56a"), 8));
        botao.AddThemeStyleboxOverride("pressed", EstiloBotao(new Color("3e9a43"), 3));
        botao.Pressed += Recomecar;
        coluna.AddChild(botao);

        coluna.AddChild(CriarTexto("ou carrega ENTER", 22, new Color("ffe9c4"), new Color("3b1d07"), 8));

        var tween = CreateTween().SetParallel();
        tween.TweenProperty(sombra, "color:a", 0.6f, 0.4);
        tween.TweenProperty(placa, "position:y", destinoY, 0.9).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        var balanco = CreateTween().SetLoops();
        balanco.TweenProperty(placa, "rotation_degrees", 1.5f, 1.4).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        balanco.TweenProperty(placa, "rotation_degrees", -1.5f, 1.4).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        // Só deixa recomeçar passado um bocadinho (para não recomeçar sem querer ao saltar).
        GetTree().CreateTimer(0.6).Timeout += () =>
        {
            if (!IsInstanceValid(botao)) return;
            podeRecomecar = true;
            botao.GrabFocus();
        };
        botao.Disabled = true;
        GetTree().CreateTimer(0.6).Timeout += () => { if (IsInstanceValid(botao)) botao.Disabled = false; };
    }

    private void Recomecar() => GetTree().ReloadCurrentScene();

    // Som de macaco quando salta ("uh-uh-ah-ah!"). Quando está gordo, faz "uff...".
    private void SomDoSalto()
    {
        if (macaco.Cansado)
        {
            somSalto.Stream = somCansado;
            somSalto.PitchScale = rng.RandfRange(0.9f, 1.05f);
        }
        else
        {
            somSalto.Stream = sonsMacaco[rng.RandiRange(0, sonsMacaco.Length - 1)];
            somSalto.PitchScale = rng.RandfRange(0.95f, 1.2f);
        }
        somSalto.Play();
    }

    // Procura um nó pelo nome em qualquer sítio dentro do Main.
    private T Encontrar<T>(string nome) where T : Node
    {
        var no = GetNodeOrNull<T>(nome) ?? FindChild(nome, true, false) as T;
        if (no == null)
            GD.PushError($"Não encontrei o nó \"{nome}\" na cena main.tscn!");
        return no;
    }

    // ----------------------------------------------------------------- AJUDANTES
    private AudioStreamPlayer CriarSom(string caminho, float volume)
    {
        var som = new AudioStreamPlayer { Stream = GD.Load<AudioStream>(caminho), VolumeDb = volume };
        AddChild(som);
        return som;
    }

    private static SystemFont _fonte;
    private static SystemFont FonteDoJogo()
    {
        _fonte ??= new SystemFont { FontNames = new[] { "Segoe UI Black", "Arial Black", "Impact" }, FontWeight = 900 };
        return _fonte;
    }

    private static Label CriarTexto(string texto, int tamanho, Color cor, Color contorno, int grossura)
    {
        var label = new Label { Text = texto, HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", tamanho);
        label.AddThemeColorOverride("font_color", cor);
        label.AddThemeColorOverride("font_outline_color", contorno);
        label.AddThemeConstantOverride("outline_size", grossura);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.35f));
        label.AddThemeConstantOverride("shadow_offset_y", 4);
        return label;
    }

    private static StyleBoxFlat EstiloBotao(Color cor, int alturaBase)
    {
        var estilo = new StyleBoxFlat
        {
            BgColor = cor,
            BorderColor = new Color("1f6b25"),
            BorderWidthLeft = 4,
            BorderWidthRight = 4,
            BorderWidthTop = 4,
            BorderWidthBottom = alturaBase
        };
        estilo.SetCornerRadiusAll(26);
        return estilo;
    }

    private static int LerRecorde()
    {
        if (!FileAccess.FileExists(FicheiroRecorde))
            return 0;
        using var f = FileAccess.Open(FicheiroRecorde, FileAccess.ModeFlags.Read);
        return f == null ? 0 : f.GetAsText().StripEdges().ToInt();
    }

    private static void GuardarRecorde(int valor)
    {
        using var f = FileAccess.Open(FicheiroRecorde, FileAccess.ModeFlags.Write);
        f?.StoreString(valor.ToString());
    }
}
