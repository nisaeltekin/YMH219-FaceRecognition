using OpenCvSharp;
using OpenCvSharp.Face;

namespace FaceRecognition
{
    // LBPH algoritmasıyla yüz tanıma: örnek kaydetme, modeli eğitme ve tahmin
    public class FaceRecognizerService : IDisposable
    {
        public const int FaceSize = 100;                  // Tüm yüz örnekleri 100x100 gri resme çevrilir
        public const string UnknownLabel = "Bilinmiyor";
        public const string NotTrainedLabel = "Yüz";      // Model eğitilmeden önce gösterilen etiket
        private const double MaxDistance = 80;            // LBPH uzaklığı bundan büyükse kişi tanınmamış sayılır

        private readonly object _sync = new object();
        private LBPHFaceRecognizer? _recognizer;
        private List<string> _labels = new List<string>();

        public string DatasetPath { get; } // Örneklerin kaydedildiği klasör: Dataset\KişiAdı\*.png

        public FaceRecognizerService(string datasetPath)
        {
            DatasetPath = datasetPath;
            Directory.CreateDirectory(DatasetPath);
        }

        public bool IsTrained
        {
            get
            {
                lock (_sync)
                {
                    return _recognizer != null;
                }
            }
        }

        public List<string> TrainedLabels
        {
            get
            {
                lock (_sync)
                {
                    return _labels.ToList();
                }
            }
        }

        // Her kişi için kaç örnek olduğu
        public Dictionary<string, int> GetSampleCounts()
        {
            return Directory.GetDirectories(DatasetPath)
                .OrderBy(folder => folder)
                .ToDictionary(folder => Path.GetFileName(folder), folder => Directory.GetFiles(folder, "*.png").Length);
        }

        // Gri görüntüden yüz bölgesini kesip 100x100 boyutuna getirir
        public static Mat PrepareFace(Mat gray, Rect area)
        {
            using Mat face = new Mat(gray, area);
            Mat result = new Mat();
            Cv2.Resize(face, result, new OpenCvSharp.Size(FaceSize, FaceSize));
            Cv2.EqualizeHist(result, result);
            return result;
        }

        // Bir yüz örneğini kişinin klasörüne kaydeder
        public void SaveSample(string label, Mat face)
        {
            string folder = Path.Combine(DatasetPath, label);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");

            if (!Cv2.ImWrite(file, face))
            {
                throw new FaceAppException("Yüz örneği kaydedilemedi:\n" + file);
            }
        }

        // Bir kişinin tüm örneklerini siler
        public void DeleteLabel(string label)
        {
            string folder = Path.Combine(DatasetPath, label);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        // Dataset klasöründeki örneklerle modeli eğitir ve kullanılan örnek sayısını döner.
        // En az 2 farklı kişi (etiket) yoksa FaceAppException fırlatır.
        public int Train()
        {
            List<Mat> images = new List<Mat>();
            List<int> ids = new List<int>();
            List<string> labels = new List<string>();

            try
            {
                foreach (string folder in Directory.GetDirectories(DatasetPath).OrderBy(f => f))
                {
                    string[] files = Directory.GetFiles(folder, "*.png");
                    if (files.Length == 0)
                    {
                        continue;
                    }

                    int id = labels.Count;
                    labels.Add(Path.GetFileName(folder));

                    foreach (string file in files)
                    {
                        Mat image = Cv2.ImRead(file, ImreadModes.Grayscale);
                        if (image.Empty())
                        {
                            image.Dispose();
                            continue;
                        }
                        if (image.Width != FaceSize || image.Height != FaceSize)
                        {
                            Cv2.Resize(image, image, new OpenCvSharp.Size(FaceSize, FaceSize));
                        }
                        images.Add(image);
                        ids.Add(id);
                    }
                }

                if (labels.Count < 2)
                {
                    throw new FaceAppException("Modeli eğitmek için en az 2 farklı kişi (etiket) gerekli.\n" +
                        $"Şu an {labels.Count} etiket var. Önce örnek ekleyin.");
                }

                LBPHFaceRecognizer recognizer = LBPHFaceRecognizer.Create();
                recognizer.Train(images, ids);

                lock (_sync)
                {
                    _recognizer?.Dispose();
                    _recognizer = recognizer;
                    _labels = labels;
                }
                return images.Count;
            }
            finally
            {
                foreach (Mat image in images)
                {
                    image.Dispose();
                }
            }
        }

        // 100x100 gri yüz için tahmin: kişi adı, güven skoru (0-100) ve tanındı mı
        public (string Label, double Confidence, bool IsKnown) Predict(Mat face)
        {
            lock (_sync)
            {
                if (_recognizer == null)
                {
                    return (NotTrainedLabel, 0, false);
                }

                _recognizer.Predict(face, out int id, out double distance);
                double confidence = Math.Clamp(100 - distance, 0, 100); // Uzaklık azaldıkça güven artar

                if (id < 0 || id >= _labels.Count || distance > MaxDistance)
                {
                    return (UnknownLabel, confidence, false);
                }
                return (_labels[id], confidence, true);
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _recognizer?.Dispose();
                _recognizer = null;
            }
        }
    }
}