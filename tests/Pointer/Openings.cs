// The 7 screenshot captions use the exact cards (from left to right) dealt by
// the rendered normal test. Replay them against an unblocked target. Keep the
// regular 24 examples and the release DLL untouched.
internal sealed partial class Campaign
{
    const string OpeningHand = "B01 B01 B01 B04 B02";
    static Example[] OpeningExamples => [
        new("Nano",   "前后交替", OpeningHand, "B04 B02 B01",     20,5,0),
        new("Komori", "翻回名牌", OpeningHand, "@0 B01 B01 B04", 20,8,0),
        new("Rin",    "保留光环", OpeningHand, "B04 B01 B01",     12,8,0),
        new("Aine",   "右右左",   OpeningHand, "B02 B04 B01",     23,8,0),
        new("Oto",    "初次龙爪", OpeningHand, "B04 C03 B01 B01", 15,7,0),
        new("Uru",    "一次集火", OpeningHand, "B04 B01 B02",     15,5,0),
        new("Shiori", "三层困意", OpeningHand, "B04 B01 B02",     14,5,0)
    ];
}
