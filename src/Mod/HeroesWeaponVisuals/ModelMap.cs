using System;
using System.Collections.Generic;
using System.Linq;

namespace HeroesWeaponVisuals;

internal static class ModelMap
{
    internal static readonly Dictionary<string, string> BlueprintToPrefab = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "39f6414c886c57c48c249f3746da0055", "d867cfe9a1dac98458f30a95bdc7f12c" },
        { "33e0182edbb058a2849af7bb3cd06aef", "2dae207c79c4e6b4489bba20d9519ed9" },
        { "de8b4c90bc205ee7b603e23da1ac6bba", "79d4c7ed417fbd84a8e550682948d47f" },
        { "09c667e0838b52b8bbf9244add52d837", "61482d2fc67cc574ca5c67bc5397caed" },
        { "8409366de9325d89ab494f7de5ded4c0", "4e62e1e44846ac744880fc67a9eef7cc" },
        { "2fab2f3bb089590582f4056fecc8676b", "8399c63546f089342ae3510379f9e1f3" },
        { "0bcefa933f20511bb4173284cc28aa2a", "3ff4859d1ba37dd44b79de6f72f44c78" },
        { "24107428f9d85593b43746ef377a50d2", "f9d466062f8585f4bb703eef3d7e64b5" },
        { "8bf121dad7435190ab0142f54fb1b418", "3368a8a5c48be0f498d6ff0d130e83a6" },
        { "c6e1f260f4a15ee881632c4e32ee788c", "bf7a2da0a19daf64bb963d14a91e8db0" },
        { "97823967b2df5e8caacade5e594f4937", "39098adc28b20b9418e212fcaed6140b" },
        { "5ec26e0f4fe153dc8814c065defb1ab5", "dd618479b254bc24892962a4e104be3f" },
        { "f474705c381b5c149cc6cf193204c171", "9dbe3508aa548e141a5da60755245566" },
        { "9963b70ce3a057a7b8d147e3f2c2ca50", "d2c74a8b41aaa8144ad826de3d5d3be1" },
        { "ed5257c5600150888e57c55fc98c9a02", "d57a868799bc74047af7f7a6f3f92009" },
        { "d96dc5f42ebe5d2b9e76c07ed544fc13", "1758c73a882d32f4c88f1259a5cb2a26" },
        { "5ffcee527b595371adcc42df09b5981b", "aa6bc50157d0e9046b4eebbeb72acd4d" },
        { "65df8a5df9015c2cbaa122e92f899eab", "4a266ba335b2ec64fb3b45cbdd85e49f" },
        { "498aa40e17195aa2bdf2877df9589ff4", "4b7a409978be8b1448715c15e53d3861" },
        { "e3599597ee705ca5b2acbbfd69646572", "cfbf8d0903a1cb84785bebae362d61af" },
        { "70627866e1d553618b046fa42b49dea9", "d08f8f51fa7b79b408fb87f428abc2ad" },
        { "db4e4651df0e56508b3c7670d3abbcbf", "abe4aa913c1332547b87809ac84cfddf" },
        { "913de4119a935f96b52d816a6d6e916b", "bd620d55642bb6f41ab711cbee7f651c" },
        { "b2cfbc25d7e656db9501372edb350ce8", "b28c11f68225931439af137adf03dc90" },
        { "3712f5d43a885ccb81e415a1dc21d157", "c7b81c9e3d2215441bd4dd14297d79fa" },
        { "85639cfb746756c2ae1ea3dc12a37a97", "f73c53dd57132e04a8363038d8212df4" },
        { "6fb9c16c5614537eb7c697fd7a46312e", "7e87ed704426d6347a4a856a615d3c1d" },
        { "3a0913fb6e785bc49b58ee204da6a559", "10a7d6d5a56f2924593865d0b2c1d910" },
        { "9e88be5801ce579798fcf99c15d9a598", "e7b0f08a1f6cd1f4aba5f6af73fb6f8d" },
        { "f94f8254e7b850748d6a0258f3ae41be", "863ba4648638f0a4a9ffe79260da8ac2" },
        { "08413993c4bf5dd7952bce7761e1f160", "d87e254d7c1637f4d88dc78b22bf0da5" },
        { "0f218e5482e65ade96fdf8b53aa4ea30", "982e6d4eece739b41b188365c9dad661" }
    };

    internal static readonly string[] PrefabGuids = BlueprintToPrefab.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    internal static int BlueprintCount => BlueprintToPrefab.Count;

    internal static bool TryGetPrefabGuid(string blueprintGuid, out string prefabGuid)
    {
        return BlueprintToPrefab.TryGetValue(blueprintGuid ?? string.Empty, out prefabGuid);
    }
}
