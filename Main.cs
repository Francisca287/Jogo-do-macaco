using Godot;

public partial class Main : Node2D
{
    public int Pontos = 0;
    public bool JogoTerminado { get; private set; } = false;

    private Label pontosLabel;
    private Timer temporizadorObstaculos;
    private Texture2D texturaLiana;
    private AudioStreamPlayer musica;

    // ---- Dificuldade (muda estes números para ficar mais fácil ou mais difícil) ----
    private float velocidadeObstaculos = 140f;      // velocidade inicial das lianas
    private const float VelocidadeMaxima = 320f;    // velocidade máxima
    private const float AumentoVelocidade = 3f;     // quanto acelera a cada liana
    private const double IntervaloInicial = 3.2;    // segundos entre lianas no início
    private const double IntervaloMinimo = 1.8;     // segundos entre lianas no máximo
    private const double ReducaoIntervalo = 0.03;

    private const string FicheiroRecorde = "user://recorde.txt";

    public override void _Ready()
    {
        pontosLabel = GetNode<Label>("PontosLabel");
        pontosLabel.ZIndex = 10;
        pontosLabel.AddThemeColorOverride("font_color", new Color("ffe066"));
        pontosLabel.AddThemeColorOverride("font_outline_color", new Color("3d2410"));
        pontosLabel.AddThemeConstantOverride("outline_size", 10);

        // Fundo animado da selva, atrás de tudo.
        var fundo = new Fundo { Name = "Fundo", ZIndex = -1 };
        AddChild(fundo);
        MoveChild(fundo, 0);

        // Música da selva, sempre a tocar em repetição.
        var musicaStream = GD.Load<AudioStream>("res://assets/musica_selva.ogg");
        if (musicaStream is AudioStreamOggVorbis ogg)
            ogg.Loop = true;
        musica = new AudioStreamPlayer { Name = "Musica", Stream = musicaStream, VolumeDb = -4 };
        AddChild(musica);
        musica.Play();

        // Obstáculos (lianas).
        texturaLiana = GD.Load<Texture2D>("res://assets/liana.png");
        temporizadorObstaculos = new Timer
        {
            Name = "TemporizadorObstaculos",
            WaitTime = IntervaloInicial,
            OneShot = false
        };
        AddChild(temporizadorObstaculos);
        temporizadorObstaculos.Timeout += CriarObstaculo;

        // Espera 3 segundos antes da primeira liana para o jogador se preparar.
        GetTree().CreateTimer(3.0).Timeout += () =>
        {
            if (IsInstanceValid(temporizadorObstaculos) && !JogoTerminado)
            {
                CriarObstaculo();
                temporizadorObstaculos.Start();
            }
        };
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (JogoTerminado && @event.IsActionPressed("ui_accept"))
            Recomecar();
    }

    private void CriarObstaculo()
    {
        if (JogoTerminado || texturaLiana == null)
            return;

        Vector2 tamanhoEcra = GetViewportRect().Size;

        // Cada liana tem um comprimento diferente (nunca tapa o ecrã todo).
        float escalaX = 0.8f;
        float escalaY = (float)GD.RandRange(0.7, 1.15);
        float altura = texturaLiana.GetHeight() * escalaY;

        // Metade das vezes pende do topo, metade cresce a partir do chão.
        bool vemDeCima = GD.Randf() < 0.5f;
        float y = vemDeCima ? altura / 2.0f : tamanhoEcra.Y - altura / 2.0f;

        var obstaculo = new Obstaculo
        {
            Name = "Obstaculo",
            Velocidade = velocidadeObstaculos,
            Position = new Vector2(tamanhoEcra.X + 100, y)
        };

        obstaculo.AddChild(new Sprite2D
        {
            Texture = texturaLiana,
            Scale = new Vector2(escalaX, escalaY),
            FlipV = !vemDeCima
        });

        // A zona de colisão é mais fina que a imagem, para ser justo.
        obstaculo.AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D
            {
                Size = new Vector2(texturaLiana.GetWidth() * escalaX * 0.4f, altura * 0.88f)
            }
        });

        AddChild(obstaculo, true);

        // Aumenta a dificuldade devagar.
        velocidadeObstaculos = Mathf.Min(velocidadeObstaculos + AumentoVelocidade, VelocidadeMaxima);
        temporizadorObstaculos.WaitTime = Mathf.Max(temporizadorObstaculos.WaitTime - ReducaoIntervalo, IntervaloMinimo);
    }

    public void GameOver()
    {
        if (JogoTerminado)
            return;

        JogoTerminado = true;
        temporizadorObstaculos.Stop();

        int recorde = LerRecorde();
        bool novoRecorde = Pontos > recorde;
        if (novoRecorde)
        {
            recorde = Pontos;
            GuardarRecorde(recorde);
        }

        // O macaco fica avermelhado e a música abranda e baixa de volume.
        var player = GetNodeOrNull<Node2D>("Player");
        if (player != null)
        {
            var piscar = CreateTween();
            piscar.TweenProperty(player, "modulate", new Color(1, 0.4f, 0.4f), 0.15);
            piscar.TweenProperty(player, "rotation", Mathf.DegToRad(-20), 0.3);
        }
        var tweenMusica = CreateTween().SetParallel();
        tweenMusica.TweenProperty(musica, "pitch_scale", 0.8f, 1.0);
        tweenMusica.TweenProperty(musica, "volume_db", -14f, 1.0);

        MostrarGameOver(recorde, novoRecorde);
    }

    // ------------------------------------------------------------
    // Ecrã de Game Over com estilo de selva (placa de madeira).
    // ------------------------------------------------------------
    private void MostrarGameOver(int recorde, bool novoRecorde)
    {
        var camada = new CanvasLayer { Name = "GameOver", Layer = 10 };
        AddChild(camada);

        // Escurece o jogo com um verde-escuro.
        var sombra = new ColorRect { Color = new Color(0.02f, 0.12f, 0.05f, 0f) };
        sombra.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        camada.AddChild(sombra);

        var centro = new CenterContainer();
        centro.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        camada.AddChild(centro);

        // Placa de madeira.
        var placa = new PanelContainer();
        var estiloPlaca = new StyleBoxFlat
        {
            BgColor = new Color("7a4a24"),
            BorderColor = new Color("3d2410"),
            ShadowColor = new Color(0, 0, 0, 0.5f),
            ShadowSize = 18,
            ShadowOffset = new Vector2(0, 8)
        };
        estiloPlaca.SetBorderWidthAll(10);
        estiloPlaca.SetCornerRadiusAll(28);
        estiloPlaca.SetContentMarginAll(36);
        placa.AddThemeStyleboxOverride("panel", estiloPlaca);
        centro.AddChild(placa);

        var coluna = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        coluna.AddThemeConstantOverride("separation", 14);
        placa.AddChild(coluna);

        // Título.
        coluna.AddChild(CriarTexto("GAME OVER", 72, new Color("ffd23f"), new Color("2b1608"), 14));

        // Macaco.
        var macaco = new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/macaco.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(150, 130)
        };
        coluna.AddChild(macaco);

        // Bananas apanhadas.
        var linhaBananas = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        linhaBananas.AddThemeConstantOverride("separation", 12);
        linhaBananas.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/banana.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(56, 56)
        });
        linhaBananas.AddChild(CriarTexto("x " + Pontos, 44, Colors.White, new Color("2b1608"), 10));
        coluna.AddChild(linhaBananas);

        // Recorde.
        string textoRecorde = novoRecorde ? "NOVO RECORDE!" : "Recorde: " + recorde;
        var cor = novoRecorde ? new Color("9cff57") : new Color("f3e2c0");
        coluna.AddChild(CriarTexto(textoRecorde, 30, cor, new Color("2b1608"), 8));

        // Botão verde "Jogar outra vez".
        var botao = new Button
        {
            Text = "Jogar outra vez",
            CustomMinimumSize = new Vector2(320, 70),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        botao.AddThemeFontSizeOverride("font_size", 32);
        botao.AddThemeColorOverride("font_color", Colors.White);
        botao.AddThemeColorOverride("font_hover_color", Colors.White);
        botao.AddThemeColorOverride("font_focus_color", Colors.White);
        botao.AddThemeColorOverride("font_outline_color", new Color("1b4d1b"));
        botao.AddThemeConstantOverride("outline_size", 8);
        botao.AddThemeStyleboxOverride("normal", EstiloBotao(new Color("43a047")));
        botao.AddThemeStyleboxOverride("hover", EstiloBotao(new Color("66bb6a")));
        botao.AddThemeStyleboxOverride("pressed", EstiloBotao(new Color("2e7d32")));
        botao.AddThemeStyleboxOverride("focus", EstiloBotao(new Color("66bb6a")));
        botao.Pressed += Recomecar;
        coluna.AddChild(botao);

        coluna.AddChild(CriarTexto("ou carrega ENTER", 20, new Color("f3e2c0"), new Color("2b1608"), 6));

        // Animações: o fundo escurece e a placa cai do topo com um ressalto.
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(sombra, "color:a", 0.65f, 0.4);
        centro.Position = new Vector2(0, -GetViewportRect().Size.Y);
        tween.TweenProperty(centro, "position:y", 0f, 0.8)
            .SetTrans(Tween.TransitionType.Bounce)
            .SetEase(Tween.EaseType.Out);

        botao.GrabFocus();
    }

    private static Label CriarTexto(string texto, int tamanho, Color cor, Color contorno, int grossura)
    {
        var label = new Label
        {
            Text = texto,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        label.AddThemeFontSizeOverride("font_size", tamanho);
        label.AddThemeColorOverride("font_color", cor);
        label.AddThemeColorOverride("font_outline_color", contorno);
        label.AddThemeConstantOverride("outline_size", grossura);
        return label;
    }

    private static StyleBoxFlat EstiloBotao(Color cor)
    {
        var estilo = new StyleBoxFlat
        {
            BgColor = cor,
            BorderColor = new Color("1b4d1b")
        };
        estilo.SetBorderWidthAll(6);
        estilo.SetCornerRadiusAll(20);
        return estilo;
    }

    private void Recomecar()
    {
        GetTree().ReloadCurrentScene();
    }

    private static int LerRecorde()
    {
        if (!FileAccess.FileExists(FicheiroRecorde))
            return 0;
        using var ficheiro = FileAccess.Open(FicheiroRecorde, FileAccess.ModeFlags.Read);
        return ficheiro == null ? 0 : ficheiro.GetAsText().StripEdges().ToInt();
    }

    private static void GuardarRecorde(int valor)
    {
        using var ficheiro = FileAccess.Open(FicheiroRecorde, FileAccess.ModeFlags.Write);
        ficheiro?.StoreString(valor.ToString());
    }

    public void AdicionarPontos(int pontos)
    {
        if (JogoTerminado)
            return;

        Pontos += pontos;
        pontosLabel.Text = "Pontos: " + Pontos;
    }
}
