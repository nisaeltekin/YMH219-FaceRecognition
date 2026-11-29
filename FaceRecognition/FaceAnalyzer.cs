using OpenCvSharp;

namespace FaceRecognition
{
    // Algılama ve tanımayı birleştiren sınıf: bir kareyi analiz eder, eğitim örneği ve yüz kaydeder
    public class FaceAnalyzer : IDisposable
    {
        private readonly FaceDetector _detector;

        public FaceRecognizerService Recognizer { get; }

        public FaceAnalyzer(string cascadePath, string datasetPath)
        {
            _detector = new FaceDetector(cascadePath);
            Recognizer = new FaceRecognizerService(datasetPath);
        }

        // Karedeki tüm yüzleri bulur ve her biri için kişi tahmini yapar
        public List<FaceResult> Analyze(Mat frame)
        {
            using Mat gray = ToGray(frame);
            List<FaceResult> results = new List<FaceResult>();

            foreach (Rect area in _detector.Detect(gray))
            {
                using Mat face = FaceRecognizerService.PrepareFace(gray, area);
                var (label, confidence, isKnown) = Recognizer.Predict(face);
                results.Add(new FaceResult(new Rectangle(area.X, area.Y, area.Width, area.Height), label, confidence, isKnown));
            }
            return results;
        }

        // Karedeki en büyük yüzü eğitim örneği olarak kaydeder; yüz yoksa false döner
        public bool SaveTrainingSample(Mat frame, string label)
        {
            using Mat gray = ToGray(frame);
            Rect[] faces = _detector.Detect(gray);
            if (faces.Length == 0)
            {
                return false;
            }

            Rect largest = faces.OrderByDescending(f => f.Width * f.Height).First();
            using Mat face = FaceRecognizerService.PrepareFace(gray, largest);
            Recognizer.SaveSample(label, face);
            return true;
        }

        // Karedeki tüm yüzleri renkli olarak klasöre kaydeder ve kaydedilen yüz sayısını döner
        public int SaveDetectedFaces(Mat frame, string folder)
        {
            Directory.CreateDirectory(folder);
            using Mat gray = ToGray(frame);
            Rect[] faces = _detector.Detect(gray);

            for (int i = 0; i < faces.Length; i++)
            {
                Rect area = Expand(faces[i], frame.Width, frame.Height, 0.15);
                using Mat crop = new Mat(frame, area);
                string file = Path.Combine(folder, $"yuz_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{i + 1}.png");
                if (!Cv2.ImWrite(file, crop))
                {
                    throw new FaceAppException("Yüz görüntüsü kaydedilemedi:\n" + file);
                }
            }
            return faces.Length;
        }

        public void Dispose()
        {
            _detector.Dispose();
            Recognizer.Dispose();
        }

        // Renkli görüntüyü griye çevirir (ışık dengeleme FaceDetector ve PrepareFace içinde yapılır)
        private static Mat ToGray(Mat frame)
        {
            Mat gray = new Mat();
            if (frame.Channels() == 1)
            {
                frame.CopyTo(gray);
            }
            else
            {
                Cv2.CvtColor(frame, gray, frame.Channels() == 4 ? ColorConversionCodes.BGRA2GRAY : ColorConversionCodes.BGR2GRAY);
            }
            return gray;
        }

        // Yüz kesitini biraz genişletir (saç ve çene de görünsün)
        private static Rect Expand(Rect area, int maxWidth, int maxHeight, double ratio)
        {
            int dx = (int)(area.Width * ratio);
            int dy = (int)(area.Height * ratio);
            int left = Math.Max(0, area.X - dx);
            int top = Math.Max(0, area.Y - dy);
            int right = Math.Min(maxWidth, area.Right + dx);
            int bottom = Math.Min(maxHeight, area.Bottom + dy);
            return new Rect(left, top, right - left, bottom - top);
        }
    }
}