using OpenCvSharp;

namespace FaceRecognition
{
    // Kameradan sürekli kare okuyan sınıf (okuma arka plan iş parçacığında yapılır)
    public class CameraService : IDisposable
    {
        private VideoCapture? _capture;
        private CancellationTokenSource? _cancellation;
        private Task? _loop;

        public bool IsRunning => _loop != null && !_loop.IsCompleted;

        public event Action<Mat>? FrameCaptured; // Yeni kare geldi (arka plan iş parçacığı; Mat saklanmamalı)
        public event Action<string>? Failed;     // Kamera beklenmedik şekilde görüntü vermeyi bıraktı

        // Kamerayı açar; kamera yoksa veya başka program kullanıyorsa FaceAppException fırlatır
        public void Start(int cameraIndex = 0)
        {
            if (IsRunning)
            {
                return;
            }

            VideoCapture capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
            if (!capture.IsOpened())
            {
                capture.Dispose();
                throw new FaceAppException("Kamera açılamadı.\n\nBilgisayarda kamera olduğundan, başka bir programın kamerayı " +
                    "kullanmadığından ve Windows Ayarlar > Gizlilik ve güvenlik > Kamera bölümünde masaüstü uygulamalarına " +
                    "izin verildiğinden emin olun.");
            }

            _capture = capture;
            _cancellation = new CancellationTokenSource();
            CancellationToken token = _cancellation.Token;
            _loop = Task.Run(() => CaptureLoop(capture, token));
        }

        public void Stop()
        {
            _cancellation?.Cancel();
            try
            {
                _loop?.Wait(2000);
            }
            catch (AggregateException)
            {
                // Döngü içindeki hata zaten Failed olayıyla bildirildi
            }

            _capture?.Dispose();
            _capture = null;
            _cancellation?.Dispose();
            _cancellation = null;
            _loop = null;
        }

        public void Dispose()
        {
            Stop();
        }

        private void CaptureLoop(VideoCapture capture, CancellationToken token)
        {
            using Mat frame = new Mat();
            int emptyFrames = 0;

            while (!token.IsCancellationRequested)
            {
                if (!capture.Read(frame) || frame.Empty())
                {
                    emptyFrames++;
                    if (emptyFrames > 50) // Yaklaşık 1 saniye boyunca görüntü gelmezse
                    {
                        Failed?.Invoke("Kameradan görüntü alınamıyor. Kamera çıkarılmış veya başka bir program tarafından kullanılıyor olabilir.");
                        return;
                    }
                    Thread.Sleep(20);
                    continue;
                }

                emptyFrames = 0;
                FrameCaptured?.Invoke(frame);
            }
        }
    }
}