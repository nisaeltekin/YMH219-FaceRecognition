namespace FaceRecognition
{
    // Görüntüde bulunan tek bir yüzün bilgileri
    public class FaceResult
    {
        public Rectangle Area { get; }    // Yüzün görüntüdeki konumu
        public string Label { get; }      // Tahmin edilen kişi ("Bilinmiyor" olabilir)
        public double Confidence { get; } // Güven skoru (0 - 100)
        public bool IsKnown { get; }      // Kayıtlı bir kişi olarak tanındı mı?

        public FaceResult(Rectangle area, string label, double confidence, bool isKnown)
        {
            Area = area;
            Label = label;
            Confidence = confidence;
            IsKnown = isKnown;
        }

        // Görüntünün üzerine yazılacak kısa metin
        public string Caption => Confidence > 0 ? $"{Label}  %{Confidence:0}" : Label;

        public override string ToString()
        {
            return Confidence > 0 ? $"{Label}  (güven: %{Confidence:0})" : Label;
        }
    }
}