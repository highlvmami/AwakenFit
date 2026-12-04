namespace AwakenFit.Domain.Stats;

/// <summary>The nine hunter stats (spec §4.1). Codes are used in JSON and the admin panel.</summary>
public enum StatType
{
    STR, // Güç
    END, // Dayanıklılık
    AGI, // Çeviklik / Hız
    PRE, // İsabet
    FLX, // Esneklik
    INT, // Zeka
    WIL, // İrade
    CHA, // Karizma
    LUK, // Şans
}
