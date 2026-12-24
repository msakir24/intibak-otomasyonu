namespace Intibak.Web.Domain;

/// <summary>
/// Yıl bazında son verilen başvuru sırası. Numara bu sayaçtan alınır; silinen taslağın numarası yeniden verilmez.
/// Sayaç tek bir UPDATE ... OUTPUT deyimiyle artırıldığı için aynı anda açılan iki taslak aynı numarayı alamaz.
/// </summary>
public class BasvuruNoSayaci
{
    public short Yil { get; set; }

    public int SonSira { get; set; }
}
