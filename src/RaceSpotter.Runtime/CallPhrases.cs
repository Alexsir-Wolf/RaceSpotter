using RaceSpotter.Core.Spotter;

namespace RaceSpotter.Runtime;

/// <summary>
/// Traduz o aviso do motor (esquerda/direita) para a chave da frase, aplicando o modo oval
/// (por dentro/por fora) e a opção de avisar três lado a lado.
/// </summary>
public static class CallPhrases
{
    public static string? KeyFor(SpotterCall call, bool ovalMode, bool insideIsLeft, bool threeWideCalls)
    {
        if (!threeWideCalls)
        {
            // Sem "três lado a lado": informa só o lado com carro.
            call = call switch
            {
                SpotterCall.ThreeWideYouOnLeft => SpotterCall.CarRight,
                SpotterCall.ThreeWideYouOnRight => SpotterCall.CarLeft,
                _ => call,
            };
        }

        if (!ovalMode)
        {
            return call switch
            {
                SpotterCall.CarLeft => "spotter.car_left",
                SpotterCall.CarRight => "spotter.car_right",
                SpotterCall.ThreeWideMiddle => "spotter.three_wide_middle",
                SpotterCall.ThreeWideYouOnLeft => "spotter.three_wide_you_on_left",
                SpotterCall.ThreeWideYouOnRight => "spotter.three_wide_you_on_right",
                SpotterCall.StillThere => "spotter.still_there",
                SpotterCall.ClearLeft => "spotter.clear_left",
                SpotterCall.ClearRight => "spotter.clear_right",
                SpotterCall.ClearAllRound => "spotter.clear_all_round",
                _ => null,
            };
        }

        // Em oval, "dentro" é o lado da curva (esquerda nas ovais anti-horárias).
        var leftIs = insideIsLeft ? "inside" : "outside";
        var rightIs = insideIsLeft ? "outside" : "inside";
        return call switch
        {
            SpotterCall.CarLeft => $"spotter.car_{leftIs}",
            SpotterCall.CarRight => $"spotter.car_{rightIs}",
            SpotterCall.ThreeWideMiddle => "spotter.three_wide_middle",
            SpotterCall.ThreeWideYouOnLeft => $"spotter.three_wide_you_on_{leftIs}",
            SpotterCall.ThreeWideYouOnRight => $"spotter.three_wide_you_on_{rightIs}",
            SpotterCall.StillThere => "spotter.still_there",
            SpotterCall.ClearLeft => $"spotter.clear_{leftIs}",
            SpotterCall.ClearRight => $"spotter.clear_{rightIs}",
            SpotterCall.ClearAllRound => "spotter.clear_all_round",
            _ => null,
        };
    }
}
