using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

namespace Intibak.Web.Services.YapayZeka;

/// <summary>
/// bge-m3 (ONNX) ile gömme. Kullanım biçimi AŞ9.1 ölçümünde doğrulandığı gibidir: SentencePiece
/// kimlikleri XLM-RoBERTa düzenine kaydırılır, ilk parçanın (CLS) çıktısı L2 ile normalize edilir, ön ek yoktur.
/// Model ilk kullanımda yüklenir (yaklaşık 1,2 GB); klasör <c>YapayZeka:ModelKlasoru</c> ayarındadır ve depoda değildir.
/// Yükleme bir kez denenir; başarısız olursa uygulama yeniden başlatılana kadar model kullanılmaz.
/// </summary>
public sealed class OnnxMetinGomucu : IMetinGomucu, IDisposable
{
    public const string KlasorAnahtari = "YapayZeka:ModelKlasoru";

    // Model en fazla 512 parça okur; ikisi başlangıç ve bitiş işaretidir. Fazlası kesilir.
    private const int EnFazlaParca = 510;

    private sealed record Model(InferenceSession Oturum, SentencePieceTokenizer Parcalayici);

    private readonly Lazy<Model?> _model;
    private readonly ILogger<OnnxMetinGomucu> _gunluk;

    public OnnxMetinGomucu(IConfiguration yapilandirma, ILogger<OnnxMetinGomucu> gunluk)
    {
        _gunluk = gunluk;
        _model = new Lazy<Model?>(() => Yukle(yapilandirma[KlasorAnahtari]));
        OnbellekDosyasi = OnbellekYolu(yapilandirma[KlasorAnahtari]);
    }

    public string? OnbellekDosyasi { get; }

    // Model klasöründe durur ve adı model dosyalarının boyutunu taşır: model değişirse eski vektörler kullanılmaz.
    private static string? OnbellekYolu(string? klasor)
    {
        if (string.IsNullOrWhiteSpace(klasor) || !Directory.Exists(klasor)) return null;
        var boyut = new DirectoryInfo(klasor).EnumerateFiles("model.onnx*").Sum(d => d.Length);
        return Path.Combine(klasor, $"mufredat-gommeleri-{boyut}.bin");
    }

    public float[]? Gom(string metin)
    {
        if (_model.Value is not { } model) return null;
        try
        {
            return Hesapla(model, metin);
        }
        catch (Exception hata)
        {
            // Hata iletisi metinden parça taşıyabileceği için yalnızca türü yazılır.
            _gunluk.LogError("Yapay zekâ modeli metni işleyemedi: {HataTuru}", hata.GetType().Name);
            return null;
        }
    }

    private Model? Yukle(string? klasor)
    {
        if (string.IsNullOrWhiteSpace(klasor))
        {
            _gunluk.LogWarning("{Anahtar} ayarı boş; içerik karşılaştırma kullanılamaz.", KlasorAnahtari);
            return null;
        }
        try
        {
            var sozlukYolu = Path.Combine(klasor, "sentencepiece.bpe.model");
            var modelYolu = Path.Combine(klasor, "model.onnx");
            if (!File.Exists(sozlukYolu) || !File.Exists(modelYolu))
            {
                _gunluk.LogWarning("Model dosyaları bulunamadı ({Klasor}); içerik karşılaştırma kullanılamaz.", klasor);
                return null;
            }
            using var sozluk = File.OpenRead(sozlukYolu);
            var parcalayici = SentencePieceTokenizer.Create(sozluk, addBeginningOfSentence: false, addEndOfSentence: false);
            TelemetriyiKapat();
            return new Model(new InferenceSession(modelYolu), parcalayici);
        }
        catch (Exception hata)
        {
            // Bozuk dosya, yetersiz bellek veya eksik yerel kitaplık: uygulama çalışmaya devam eder.
            _gunluk.LogError(hata, "Yapay zekâ modeli yüklenemedi ({Klasor}).", klasor);
            return null;
        }
    }

    // ONNX Runtime'ın resmî paketi varsayılan olarak Microsoft'a kullanım verisi gönderir (paketteki Privacy.md). Sistem
    // çalışırken dışarıya istek yapmamalıdır; değişken, yerel kitaplık başlatılmadan önce verilmelidir. Windows dışında
    // .NET'in verdiği değişkeni yerel kitaplık görmeyebileceği için sunucuda da ORT_DISABLE_TELEMETRY=1 tanımlanmalıdır.
    private static void TelemetriyiKapat()
    {
        Environment.SetEnvironmentVariable("ORT_DISABLE_TELEMETRY", "1");
        OrtEnv.Instance().DisableTelemetryEvents();
    }

    private static float[] Hesapla(Model model, string metin)
    {
        // XLM-RoBERTa kimlikleri: <s>=0, <pad>=1, </s>=2, <unk>=3; diğer parçalar SentencePiece kimliği + 1.
        long[] kimlik = [0, .. model.Parcalayici.EncodeToIds(metin).Take(EnFazlaParca).Select(i => i == 0 ? 3L : i + 1L), 2];

        var boyut = new[] { 1, kimlik.Length };
        List<NamedOnnxValue> girdiler =
        [
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(kimlik, boyut)),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(Enumerable.Repeat(1L, kimlik.Length).ToArray(), boyut)),
        ];
        if (model.Oturum.InputMetadata.ContainsKey("token_type_ids"))
            girdiler.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(new long[kimlik.Length], boyut)));

        using var cikti = model.Oturum.Run(girdiler);
        var parcalar = cikti[0].AsTensor<float>(); // [1, parça, boyut]
        var vektor = new float[parcalar.Dimensions[2]];
        for (var d = 0; d < vektor.Length; d++) vektor[d] = parcalar[0, 0, d];

        var boy = MathF.Sqrt(vektor.Sum(x => x * x));
        for (var d = 0; d < vektor.Length; d++) vektor[d] /= boy;
        return vektor;
    }

    public void Dispose()
    {
        if (_model.IsValueCreated) _model.Value?.Oturum.Dispose();
    }
}
