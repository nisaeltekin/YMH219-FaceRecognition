using OpenCvSharp;

namespace FaceRecognition
{
    // Haar Cascade modeliyle görüntüdeki yüzleri bulan sınıf
    public class FaceDetector : IDisposable
    {
        private const int MaxDetectionSize = 900;                  // Büyük fotoğraflar arama için bu boyuta küçültülür
        private static readonly double[] Angles = { 0, -20, 20 };  // Başı eğik yüzler için döndürülerek de aranır

        private readonly CascadeClassifier _cascade;
        private readonly object _sync = new object();

        // Model dosyası yoksa veya okunamıyorsa FaceAppException fırlatır
        public FaceDetector(string cascadePath)
        {
            if (!File.Exists(cascadePath))
            {
                throw new FaceAppException("Yüz algılama model dosyası bulunamadı:\n" + cascadePath +
                    "\n\nhaarcascade_frontalface_alt2.xml dosyasının projedeki Models klasöründe olduğundan emin olun.");
            }

            try
            {
                _cascade = new CascadeClassifier(cascadePath);
            }
            catch (OpenCVException ex)
            {
                throw new FaceAppException("Yüz algılama model dosyası okunamadı:\n" + cascadePath, ex);
            }

            if (_cascade.Empty())
            {
                _cascade.Dispose();
                throw new FaceAppException("Yüz algılama model dosyası bozuk veya geçersiz:\n" + cascadePath);
            }
        }

        // Gri görüntüdeki tüm yüzleri bulur (aynı karede birden fazla yüz olabilir)
        public Rect[] Detect(Mat gray)
        {
            // 1) Büyük fotoğrafları küçült: hem hızlanır hem de küçük yanlış algılamalar azalır
            double scale = Math.Min(1.0, (double)MaxDetectionSize / Math.Max(gray.Width, gray.Height));
            using Mat small = new Mat();
            if (scale < 1.0)
            {
                Cv2.Resize(gray, small, new OpenCvSharp.Size(0, 0), scale, scale, InterpolationFlags.Area);
            }
            else
            {
                gray.CopyTo(small);
            }

            // 2) CLAHE: ışığı bölge bölge dengeler (parlak gökyüzü yüzleri karartmasın)
            using (CLAHE clahe = Cv2.CreateCLAHE(2.0, new OpenCvSharp.Size(8, 8)))
            {
                clahe.Apply(small, small);
            }

            // 3) Düz ve döndürülmüş görüntülerde ara, aynı yüzü iki kez sayma
            int minSize = Math.Max(40, (int)(Math.Min(small.Width, small.Height) * 0.09));
            List<Rect> faces = new List<Rect>();
            foreach (double angle in Angles)
            {
                foreach (Rect face in DetectRotated(small, angle, minSize))
                {
                    if (!faces.Any(existing => IsSameFace(existing, face)))
                    {
                        faces.Add(face);
                    }
                }
            }

            // 4) Sonuçları orijinal boyuta geri çevir ve görüntü sınırları içinde tut
            Rect bounds = new Rect(0, 0, gray.Width, gray.Height);
            return faces
                .Select(f => new Rect((int)(f.X / scale), (int)(f.Y / scale), (int)(f.Width / scale), (int)(f.Height / scale)))
                .Select(f => f.Intersect(bounds))
                .Where(f => f.Width > 10 && f.Height > 10)
                .ToArray();
        }

        public void Dispose()
        {
            _cascade.Dispose();
        }

        // Görüntüyü verilen açıyla döndürüp yüz arar, bulunan yüzleri döndürülmemiş görüntüdeki yerine taşır
        private Rect[] DetectRotated(Mat image, double angle, int minSize)
        {
            if (angle == 0)
            {
                return RunCascade(image, minSize);
            }

            Point2f center = new Point2f(image.Width / 2f, image.Height / 2f);
            using Mat rotation = Cv2.GetRotationMatrix2D(center, angle, 1.0);
            using Mat rotated = new Mat();
            Cv2.WarpAffine(image, rotated, rotation, image.Size());

            using Mat inverse = new Mat();
            Cv2.InvertAffineTransform(rotation, inverse);

            return RunCascade(rotated, minSize)
                .Select(face => MapBack(face, inverse))
                .ToArray();
        }

        private Rect[] RunCascade(Mat image, int minSize)
        {
            lock (_sync) // Kamera ve arayüz aynı anda kullanabilir
            {
                return _cascade.DetectMultiScale(image, 1.1, 5, HaarDetectionTypes.ScaleImage,
                    new OpenCvSharp.Size(minSize, minSize));
            }
        }

        // Döndürülmüş görüntüdeki yüzün merkezini ters dönüşümle orijinal görüntüye taşır
        private static Rect MapBack(Rect face, Mat inverse)
        {
            double cx = face.X + face.Width / 2.0;
            double cy = face.Y + face.Height / 2.0;
            double x = inverse.At<double>(0, 0) * cx + inverse.At<double>(0, 1) * cy + inverse.At<double>(0, 2);
            double y = inverse.At<double>(1, 0) * cx + inverse.At<double>(1, 1) * cy + inverse.At<double>(1, 2);
            return new Rect((int)(x - face.Width / 2.0), (int)(y - face.Height / 2.0), face.Width, face.Height);
        }

        // İki kutudan birinin merkezi diğerinin içindeyse aynı yüz sayılır
        private static bool IsSameFace(Rect a, Rect b)
        {
            OpenCvSharp.Point centerA = new OpenCvSharp.Point(a.X + a.Width / 2, a.Y + a.Height / 2);
            OpenCvSharp.Point centerB = new OpenCvSharp.Point(b.X + b.Width / 2, b.Y + b.Height / 2);
            return a.Contains(centerB) || b.Contains(centerA);
        }
    }
}