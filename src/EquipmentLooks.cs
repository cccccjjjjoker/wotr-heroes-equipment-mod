namespace HeroesEquipmentMod;

// The first 21 entries are held models. The rest use race-specific equipment entities.
// Palette order matches the four swatches in the reviewed appearance sheet.
internal sealed partial class EquipmentLook
{
    internal static readonly EquipmentLook[] All =
    {
        new(1, "1e3c4d5e95b254c18bbbf1ec41442c17", "3466f4a656d56bc4d9fd22c546f9b8f8", 0x654399, 0x3688d9, 0x342256, 0xc83fba), // moonblade
        new(2, "701c45089c3e56c9807dfc8fab3298e4", "c32f8c1d1f6ac8c4b90cbfca3d1390e0", 0xf77719, 0xffc452, 0x90271d, 0xffdf69), // armageddons-blade
        new(3, "b8c37655f8b950afa87205216dcdc5c2", "bcb135394cedd474e9547b5856f1cb3f", 0xa8bfd6, 0xc79852, 0x543c2e, 0x38abf8), // titans-gladius
        new(4, "ea60b6b1305852de9ba5df14411e30c4", "31ea6435ed756324c97669c6ab3bfa9d", 0x454055, 0x985658, 0x362333, 0xdf2445), // blackshard-dead-knight
        new(5, "fe39ae9f8b705e29802725637e01539e", "7ffd2599aa5b3c34c8b34d1028eaa39a", 0xd9dbe0, 0xd8ac58, 0x997046, 0x3453cf), // sword-of-judgement
        new(6, "a0361b78c5965098b1ec9569cd06127c", "d2afdbf1a5d154b47a51542e95e7c498", 0xb3c7d5, 0xb78139, 0x543922, 0x6785b6), // axe-of-mountain-lords
        new(7, "79e1cf1b10df51198b276513aec5768a", "5f84eac63bb5f4846b31d675e1f2b155", 0x545370, 0xb99277, 0x48383d, 0xa9b6cb), // minotaurs-axe
        new(8, "e4cb7420441d5bf2981a5abff5f04981", "20882006f8f028241b79612be9b87e18", 0xc7d1db, 0xd3a258, 0x63482f, 0x446eb6), // knights-honor-lance
        new(9, "1343a739bc87526d9ad31f8b77be0af3", "ffa10853efd32574ab50bff44f9baf85", 0x829b9e, 0xc2ac83, 0x594032, 0x729aa6), // hollow-reaper-scythe
        new(10, "ae09a142d8f550feab4d2ae446978fe9", "ffa10853efd32574ab50bff44f9baf85", 0xa77e65, 0xffd587, 0x742c2d, 0xf35639), // crimson-scythe
        new(11, "22afb764c61c55c591dc1f4cecd41c57", "6d02fb7459aa98c43b73835110b35230", 0xa3b6c2, 0xb38b54, 0x604634, 0x5ec7f7), // titan-storm-fauchard
        new(12, "7706110b3bed55c985e17eaa02171a9a", "2c45dda7840f9c248915ca37378c8515", 0x55525a, 0x9a6251, 0x392d2b, 0xd33225), // avatar-of-war-glaive
        new(13, "29cc668766aa56ea8d95feb49127ec75", "373848f48b8b72e44b7895f01e77b4a8", 0xefa532, 0xf4c462, 0xc2d4eb, 0x31cdd6), // staff-of-sar-issus
        new(14, "2d13bc96f93c5c208820f0999d60deca", "73cfc77dbe9980d4f90962886fdc0f26", 0xc7bba7, 0xb04432, 0x503423, 0x803221), // centaurs-bow
        new(15, "fed54ca685d1503d8dc3f5e0d2f78451", "2d9c587de132367408c9961d528169b3", 0x28886e, 0x72e5af, 0x153e35, 0xb2ffe1), // emerald-yumi-bow
        new(16, "576a7b5b1aae5255b93e5df4e48f416e", "2d4fe041fc5d12044a3c8c4321bcd566", 0x716039, 0x98b74e, 0x44351e, 0x65d1b1), // shroomwood-bow
        new(17, "fdf17447438a5d758b1f23e596af7f0a", "56b884a8b55a70c4d956792c366a1937", 0x93613a, 0xb9bdba, 0x513722, 0xd6ac72), // marksman-crossbow
        new(18, "93a591e830195b8e9554bb3b9b166a4c", "e60a5376bb800e148a7a5567b11a6769", 0xb47639, 0x496682, 0x60351e, 0xe5b055), // ideal-crossbow
        new(19, "425caa9eb8f75b0cb87007f25154c36a", "6cecca0fc5425e444b09aba4d342be33", 0x685044, 0x8694a1, 0x312321, 0xb02f38), // pirate-crossbow
        new(20, "04f33beb3a885c2280e2a6204d2e0ff3", "dd0db33de69744442ad232d1dfa02af4", 0x714431, 0xb9b6b3, 0x3d2b25, 0xdbd0b0), // dwarven-shield
        new(21, "dbdd3573e6a351ad924fea6584a48ce4", "3261ac644edd06349854355d9c3d223d", 0xb01f0e, 0xffb23a, 0x68150d, 0xffdb71), // flamegold-shield
        new(22, "2eebbe370877589bbac66de4cff5bf60", "4c66bd5edb27a9b48be95e78eabd4bea", 0x78392b, 0xe4a948, 0x38252a, 0xf8c361), // shantiri-armor
        new(23, "7ea41481381954c987814e460842ec94", "d0f5aa77f9fd01e4f89131c32c098465", 0x4a345f, 0xc7a7a4, 0x211b32, 0xc643ed), // ribcage-armor
        new(24, "d8aea9b25e105d6d9e182635541b8fa2", "549b7ea35bb9d36468cc6591f4bcca05", 0x465a6d, 0xc7d9e6, 0x192736, 0xe6f2fa), // armor-of-legendary-hero
        new(25, "7677c10d4313591281883ce3870cddbd", "4a88598470f24270beed96583be23602", 0x69402e, 0xae9576, 0x35231d, 0xc2c6c9), // pirate-armour
        new(26, "28f6d4a706805f63892ef38ec9e09b31", "b1d9b7147de39264dbd5ce54f2257532", 0x249c9c, 0xc0e4e2, 0x10385b, 0x36c79e), // robe-of-the-prophet
        new(27, "1ccc97d0f67452dabc42b4a5dfd885bf", "cd03b62932894cbba70377c6d68618fa", 0x19845e, 0xa4dcd7, 0x0d3536, 0x33cbcd), // humble-coif-of-the-prophet
        new(28, "b4c061f3b998564094762c3068033ca1", "75d17a2a9833458a8a2b150a30a5e4b6", 0xd0c9be, 0xdbaa52, 0x554d47, 0xffe19d), // thunderblades-helmet
        new(29, "2bd3106fbcb9526db0c5277420b04552", "9935f8e6b53649299f0b6eacb5e3821b", 0x616060, 0xccbe94, 0x282428, 0xb13e24), // helmet-of-naga-lord
        new(30, "b72957819a235c76906531c7458bf32b", "3877d3dbf608b8f479ec85c853e3f7a5", 0x398255, 0x86c686, 0x1c2929, 0xb3e4bd), // all-seeing-crown
        new(31, "4223e6b80e955c6380196a90f8c1b696", "be2de5342568494da6fc3b6263700b67", 0x12597e, 0x84b838, 0x0e283d, 0x42ad9c), // cloak-of-sylanna
        new(32, "27b757d7731f54c5af1e31636a93b757", "e31a1e62dc0243959d6595990c0c28e7", 0x1d9d9c, 0x8de4d9, 0x115072, 0x9ddd71), // spaulders-of-the-prophet
        new(33, "083fbef5375252309ee237ee926fe083", "21454984c0ac4743b21b6e710dfa7a46", 0xab2015, 0xf6b849, 0x540f12, 0xf37f27), // cloak-of-arkath
        new(34, "28ae3c50705d5be887f6752e1d794740", "b1a58056f1fd4ffb8249a61cac9dbb71", 0x603189, 0xb88a57, 0x2c183e, 0xa476c1), // cloak-of-malassa
        new(35, "a71b9195f671545ba496f0d664d04900", "e1d0db9dd1b04e2399de74efe20ea7f7", 0x9c4229, 0xcfaa83, 0x48231d, 0xde7d4f), // cloak-of-ylath
        new(36, "e0a5c314593759498c3f9f4210a82d6a", "ad645fc289b94ce3bb222e1c7330e88c", 0x552942, 0xb54d89, 0x21192f, 0x962764), // shadow-double-cloak
        new(37, "8b4b3d34b7aa549bbb36bfc05bc695ac", "e466f9d3ba44bb94789915a96386ece8", 0x584132, 0xd19e66, 0x342c28, 0xae3929), // winterwind-bracers
        new(38, "19dcddca213c5f4c90fad8e205561eed", "7a68413bda2dd7d4ea27ec0f38fea23d", 0x188e89, 0xbbe0d3, 0x164850, 0x40dcd4), // libram-of-the-prophet
        new(39, "34eff5e894cd5098baf291935ffa8793", "7a68413bda2dd7d4ea27ec0f38fea23d", 0x5a3835, 0xcdb6af, 0x2b2024, 0x88b8a2), // bracelet-of-the-druid
        new(40, "7154bb3dc486592985a8fb9eb505ee88", "401b9629efa98064fa4e87ddd8fb166a", 0xc88c38, 0xffd67d, 0x774326, 0xf9bc42), // pauldrons-of-the-protector
        new(41, "362df6af9a615459bccfc35e5125bfb9", "837701e8795444f2ab04267c562cc356", 0xd89a28, 0xffdf81, 0x8a4b14, 0xaed6ed), // gauntlets-of-giant-slayer
        new(42, "8b5b94b0d4685285a8b41c5b69eaec02", "6c64d8a3503948cf83c0c050e825b87a", 0x383237, 0xd39e39, 0x191922, 0xf3ce71), // gauntlets-of-the-minotaur
        new(43, "c1a44ffd8a5a55ff8c56f11cc864e876", "08ce8cb9653c427a9bd515647ff33c70", 0x399434, 0xb4cca3, 0x23302b, 0x91dc5b), // boots-of-the-wayfarer
        new(44, "3ad82d702ce256639ce8d1ff297600cb", "c626ba023aac4716963d0ec4fc413258", 0x884624, 0xe4a525, 0x4a2619, 0x2898d6), // sandals-of-the-blessed
        new(45, "527dad42445d54a08979ae2a49e5ae0b", "c86976decf4e439d8f8fae4bb9bbd594", 0x674783, 0xd6bca1, 0x34233c, 0xd433ea), // bone-boots
        new(46, "755184766c2f529fb0f89a38699a18d2", "e696aee7ab8c45a3835727a17281206c", 0x714930, 0xb28a5a, 0x37261e, 0x96918b), // boots-of-the-explorer
    };
}
