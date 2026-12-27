// Replay the five opening cards and any cards created after the initial draw.
// Keep the regular examples and the release DLL untouched.
internal sealed partial class Campaign
{
    const string OpeningHand = "B01 B01 B01 B04 B02";
    static Example[] OpeningExamples => [
        new("Nano",   "前后交替", OpeningHand+" T01", "B04 B02 B01", 20,5,0),
        new("Komori", "翻回名牌", OpeningHand+" T03", "T03 B01 B04",  9,9,0),
        new("Rin",    "保留光环", OpeningHand, "B04 B01 B01",     12,8,0),
        new("Aine",   "右右左",   OpeningHand, "B02 B04 B01",     23,8,0),
        new("Oto",    "初次龙爪", OpeningHand, "B04 C03 B01 B01", 15,7,0),
        new("Uru",    "一次集火", OpeningHand, "B04 B01 B02",     15,5,0),
        new("Shiori", "六层困意", OpeningHand, "B04 B01 B02",     26,5,1)
    ];
}
