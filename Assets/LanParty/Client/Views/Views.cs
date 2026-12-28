using LanParty.Core;

namespace LanParty.Client
{
    public static partial class Views
    {
        private static GameView Make(Minigame g)
        {
            switch (g)
            {
                case LobbyGame _: return new LobbyView();
                case Keksbruch _: return new KeksbruchView();
                case VollBesetzt _: return new VollBesetztView();
                case Kurvenkoller _: return new KurvenkollerView();
                case SchreibtischGP _: return new SchreibtischGPView();
                case SchafImSchafspelz _: return new SchafImSchafspelzView();
                case Schneeballschlacht _: return new SchneeballschlachtView();
                case Pizzaturm _: return new PizzaturmView();
                case PixelPicasso _: return new PixelPicassoView();
                case Fahndung _: return new FahndungView();
                case Taktlos _: return new TaktlosView();
                case HeisseKartoffel _: return new HeisseKartoffelView();
                case Kruemelgolf _: return new KruemelgolfView();
                case BodenIstLava _: return new BodenIstLavaView();
                case Huehnerhaufen _: return new HuehnerhaufenView();
                case MamaKommt _: return new MamaKommtView();
                case Sturzflug _: return new SturzflugView();
                default: return null;
            }
        }
    }
}
