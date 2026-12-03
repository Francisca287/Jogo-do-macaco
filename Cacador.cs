using Godot;

// O caçador: corre sempre para a direita atrás do macaco, cada vez mais depressa.
// Se o macaco parar ou ficar para trás, o caçador apanha-o com a rede.
// As animações estão no nó "Animacao" (AnimatedSprite2D) dentro da cena main.tscn.
public partial class Cacador : Node2D
{
    private const float VelocidadeInicial = 210f;
    private const float AumentoPorSegundo = 4.5f;
    private const float VelocidadeMaxima = 315f;
    private const float FolgaParaOMacaco = 22f;   // o caçador é sempre um pouco mais lento que o macaco
    private const float DistanciaMaxima = 520f;   // nunca fica mais longe do que isto (para nunca estares a salvo)

    public float Velocidade { get; private set; } = VelocidadeInicial;
    public bool Ativo = false;

    private AnimatedSprite2D _anim;

    public override void _Ready()
    {
        _anim = GetNode<AnimatedSprite2D>("Animacao");
        _anim.Play("correr");
    }

    // Avança o caçador. Devolve true se apanhou o macaco.
    public bool Avancar(float delta, float xMacaco, float velocidadeMacaco)
    {
        if (!Ativo)
            return false;

        float maximo = Mathf.Min(VelocidadeMaxima, velocidadeMacaco - FolgaParaOMacaco);
        Velocidade = Mathf.Min(Velocidade + AumentoPorSegundo * delta, maximo);
        float x = Position.X + Velocidade * delta;

        // Não deixa o macaco fugir demasiado: o caçador "apanha atalhos".
        if (xMacaco - x > DistanciaMaxima)
            x = xMacaco - DistanciaMaxima;

        Position = new Vector2(x, Position.Y);
        _anim.SpeedScale = Velocidade / 170f;

        // A rede chega ao macaco quando estão quase lado a lado.
        return x + 55 >= xMacaco;
    }

    public void Apanhar()
    {
        Ativo = false;
        _anim.SpeedScale = 1;
        _anim.Play("apanhar");
    }

    public void Parar()
    {
        Ativo = false;
        _anim.Pause();
    }
}
