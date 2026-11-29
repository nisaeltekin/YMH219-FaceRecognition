using System.Diagnostics;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace FaceRecognition
{
    public partial class Form1 : Form
    {
        // Renkler
        private static readonly Color HeaderColor = Color.FromArgb(30, 39, 46);
        private static readonly Color BackgroundColor = Color.FromArgb(245, 246, 250);
        private static readonly Color GreenColor = Color.FromArgb(39, 174, 96);
        private static readonly Color RedColor = Color.FromArgb(231, 76, 60);
        private static readonly Color BlueColor = Color.FromArgb(41, 128, 185);
        private static readonly Color OrangeColor = Color.FromArgb(230, 126, 34);
        private static readonly Color PurpleColor = Color.FromArgb(142, 68, 173);
        private static readonly Color GrayColor = Color.FromArgb(127, 140, 141);
        private static readonly Color DisabledColor = Color.FromArgb(205, 210, 214);

        private const int SamplesPerPerson = 20; // Kameradan bir seferde eklenen örnek sayısı

        // Veriler bilgisayarın Belgeler klasöründe tutulur (depoya yüklenmez)
        private static readonly string DataFolder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "YMH219-FaceRecognition");
        private static readonly string DetectedFacesFolder = Path.Combine(DataFolder, "AlgilananYuzler");

        private readonly FaceAnalyzer? _analyzer;  // Model dosyası yoksa null
        private readonly string? _startupError;
        private readonly CameraService _camera = new CameraService();

        private Mat? _currentImage;                 // Resim modunda seçilen görüntü
        private volatile bool _frameInProgress;     // Arayüz bir önceki kareyi göstermeden yenisini gönderme
        private volatile bool _saveFacesRequested;  // Bir sonraki karedeki yüzleri kaydet
        private volatile bool _privacyMode = true;  // Ekranda yüzleri pikselleştir (gizlilik)
        private volatile string _sampleLabel = "";
        private int _samplesRemaining;              // Kameradan toplanacak kalan örnek sayısı
        private int _frameCounter;

        // Üst bölüm
        private readonly Panel pnlHeader = new Panel();
        private readonly Label lblMode = new Label();

        // Görüntü alanı
        private readonly PictureBox picView = new PictureBox();

        // Sağ panel
        private readonly Panel pnlRight = new Panel();
        private readonly Button btnStartCamera = new Button();
        private readonly Button btnStopCamera = new Button();
        private readonly Button btnSelectImage = new Button();
        private readonly Label lblFaceCount = new Label();
        private readonly CheckBox chkPrivacy = new CheckBox();
        private readonly ListBox lstFaces = new ListBox();
        private readonly Button btnSaveFaces = new Button();
        private readonly Button btnOpenFolder = new Button();
        private readonly TextBox txtPersonName = new TextBox();
        private readonly Button btnAddSamples = new Button();
        private readonly Button btnDeleteLabel = new Button();
        private readonly ProgressBar prgSamples = new ProgressBar();
        private readonly ListBox lstLabels = new ListBox();
        private readonly Button btnTrain = new Button();
        private readonly Label lblModel = new Label();

        // Durum çubuğu
        private readonly StatusStrip statusStrip = new StatusStrip();
        private readonly ToolStripStatusLabel lblStatus = new ToolStripStatusLabel();

        public Form1()
        {
            InitializeComponent();
            Font = new Font("Segoe UI", 10);
            Text = "Yüz Algılama ve Tanıma - YMH219";
            ClientSize = new System.Drawing.Size(1200, 740);
            MinimumSize = new System.Drawing.Size(1100, 760);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BackgroundColor;

            try
            {
                string cascadePath = Path.Combine(AppContext.BaseDirectory, "Models", "haarcascade_frontalface_alt2.xml");
                _analyzer = new FaceAnalyzer(cascadePath, Path.Combine(DataFolder, "Dataset"));
            }
            catch (FaceAppException ex)
            {
                _startupError = ex.Message;
            }

            CreateHeader();
            CreateViewArea();
            CreateRightPanel();
            statusStrip.Items.Add(lblStatus);
            statusStrip.SizingGrip = false;

            Panel pnlView = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
            pnlView.Controls.Add(picView);

            Controls.Add(pnlView);
            Controls.Add(pnlRight);
            Controls.Add(pnlHeader);
            Controls.Add(statusStrip);

            ConnectEvents();
            RefreshLabels();
            UpdateUi();
        }

        // ---------------- ARAYÜZ ----------------

        private void CreateHeader()
        {
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Height = 64;
            pnlHeader.BackColor = HeaderColor;

            pnlHeader.Controls.Add(new Label
            {
                Text = "Yüz Algılama ve Tanıma",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 18),
                AutoSize = true,
                Location = new System.Drawing.Point(16, 6)
            });
            pnlHeader.Controls.Add(new Label
            {
                Text = "OpenCV (Haar Cascade + LBPH) - Yalnızca ders kapsamında, gönüllü ve yerel örneklerle kullanılır",
                ForeColor = Color.Silver,
                Font = new Font("Segoe UI", 9),
                AutoSize = true,
                Location = new System.Drawing.Point(19, 40)
            });

            lblMode.Dock = DockStyle.Right;
            lblMode.Width = 380;
            lblMode.TextAlign = ContentAlignment.MiddleRight;
            lblMode.Padding = new Padding(0, 0, 18, 0);
            lblMode.Font = new Font("Segoe UI", 13, FontStyle.Bold);
            pnlHeader.Controls.Add(lblMode);
        }

        private void CreateViewArea()
        {
            picView.Dock = DockStyle.Fill;
            picView.SizeMode = PictureBoxSizeMode.Zoom;
            picView.BackColor = Color.FromArgb(20, 24, 28);
            picView.Paint += PicView_Paint;
        }

        private void CreateRightPanel()
        {
            pnlRight.Dock = DockStyle.Right;
            pnlRight.Width = 390;
            pnlRight.Padding = new Padding(0, 8, 12, 8);
            pnlRight.AutoScroll = true;

            // 1) Görüntü kaynağı
            GroupBox grpSource = CreateGroup("Görüntü Kaynağı", 4, 84);
            StyleButton(btnStartCamera, "Kamera Başlat", GreenColor, new Rectangle(12, 30, 120, 38));
            StyleButton(btnStopCamera, "Durdur", RedColor, new Rectangle(140, 30, 90, 38));
            StyleButton(btnSelectImage, "Görüntü Seç", BlueColor, new Rectangle(238, 30, 120, 38));
            grpSource.Controls.AddRange(new Control[] { btnStartCamera, btnStopCamera, btnSelectImage });

            // 2) Algılanan yüzler
            GroupBox grpFaces = CreateGroup("Algılanan Yüzler", 96, 214);
            lblFaceCount.Bounds = new Rectangle(12, 26, 160, 24);
            lblFaceCount.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            chkPrivacy.Text = "Gizlilik modu";
            chkPrivacy.Checked = true;
            chkPrivacy.AutoSize = true;
            chkPrivacy.Location = new System.Drawing.Point(230, 25);
            chkPrivacy.Font = new Font("Segoe UI", 10);
            lstFaces.Bounds = new Rectangle(12, 52, 346, 104);
            lstFaces.IntegralHeight = false;
            lstFaces.Font = new Font("Segoe UI", 10.5f);
            StyleButton(btnSaveFaces, "Yüzleri Kaydet", PurpleColor, new Rectangle(12, 164, 170, 38));
            StyleButton(btnOpenFolder, "Klasörü Aç", GrayColor, new Rectangle(188, 164, 170, 38));
            grpFaces.Controls.AddRange(new Control[] { lblFaceCount, chkPrivacy, lstFaces, btnSaveFaces, btnOpenFolder });

            // 3) Eğitim / veri ekleme
            GroupBox grpTraining = CreateGroup("Eğitim ve Veri Ekleme", 318, 330);
            grpTraining.Controls.Add(new Label { Text = "Kişi adı (etiket):", AutoSize = true, Location = new System.Drawing.Point(12, 30) });
            txtPersonName.Bounds = new Rectangle(140, 27, 218, 28);
            txtPersonName.MaxLength = 30;
            StyleButton(btnAddSamples, $"{SamplesPerPerson} Örnek Ekle", OrangeColor, new Rectangle(12, 64, 170, 38));
            StyleButton(btnDeleteLabel, "Seçili Etiketi Sil", GrayColor, new Rectangle(188, 64, 170, 38));
            prgSamples.Bounds = new Rectangle(12, 110, 346, 14);
            prgSamples.Maximum = SamplesPerPerson;
            grpTraining.Controls.Add(new Label { Text = "Kayıtlı kişiler ve örnek sayıları:", AutoSize = true, Location = new System.Drawing.Point(12, 132) });
            lstLabels.Bounds = new Rectangle(12, 156, 346, 76);
            lstLabels.IntegralHeight = false;
            StyleButton(btnTrain, "Modeli Eğit", BlueColor, new Rectangle(12, 240, 346, 38));
            lblModel.Bounds = new Rectangle(12, 284, 346, 40);
            lblModel.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            grpTraining.Controls.AddRange(new Control[] { txtPersonName, btnAddSamples, btnDeleteLabel, prgSamples, lstLabels, btnTrain, lblModel });

            pnlRight.Controls.AddRange(new Control[] { grpSource, grpFaces, grpTraining });
        }

        private static GroupBox CreateGroup(string title, int top, int height)
        {
            return new GroupBox
            {
                Text = title,
                Bounds = new Rectangle(0, top, 372, height),
                Font = new Font("Segoe UI Semibold", 10.5f)
            };
        }

        private static void StyleButton(Button button, string text, Color color, Rectangle bounds)
        {
            button.Text = text;
            button.Bounds = bounds;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = color;
            button.Tag = color; // Asıl renk (pasif olunca griye dönüp geri gelebilsin)
            button.ForeColor = Color.White;
            button.Font = new Font("Segoe UI Semibold", 10);
            button.Cursor = Cursors.Hand;
        }

        // Henüz görüntü yokken ortada yönlendirme yazısı göster
        private void PicView_Paint(object? sender, PaintEventArgs e)
        {
            if (picView.Image != null)
            {
                return;
            }

            string text = _analyzer == null
                ? "Yüz algılama modeli yüklenemedi.\nAyrıntı için durum çubuğuna bakın."
                : "Kamerayı başlatın veya bir görüntü seçin";
            using Font font = new Font("Segoe UI", 14);
            TextRenderer.DrawText(e.Graphics, text, font, picView.ClientRectangle, Color.Gray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        // ---------------- OLAYLAR ----------------

        private void ConnectEvents()
        {
            _camera.FrameCaptured += Camera_FrameCaptured;
            _camera.Failed += message => RunOnUi(() =>
            {
                _camera.Stop();
                UpdateUi();
                ShowError(message, "Kamera Hatası");
            });

            btnStartCamera.Click += BtnStartCamera_Click;
            btnStopCamera.Click += (s, e) => StopCamera();
            btnSelectImage.Click += BtnSelectImage_Click;
            btnSaveFaces.Click += BtnSaveFaces_Click;
            btnOpenFolder.Click += (s, e) => OpenFolder(DetectedFacesFolder);
            btnAddSamples.Click += BtnAddSamples_Click;
            btnDeleteLabel.Click += BtnDeleteLabel_Click;
            btnTrain.Click += BtnTrain_Click;
            lstLabels.SelectedIndexChanged += (s, e) => UpdateUi();
            chkPrivacy.CheckedChanged += (s, e) =>
            {
                _privacyMode = chkPrivacy.Checked;
                ProcessCurrentImage(); // Resim modundaysa görüntüyü hemen yenile
            };

            Shown += Form1_Shown;
            FormClosing += (s, e) =>
            {
                _camera.Dispose();
                _analyzer?.Dispose();
                _currentImage?.Dispose();
            };
        }

        private async void Form1_Shown(object? sender, EventArgs e)
        {
            if (_startupError != null)
            {
                SetStatus("Model dosyası bulunamadı - yüz algılama kullanılamıyor.");
                ShowError(_startupError, "Model Dosyası Hatası");
                return;
            }

            // Daha önce en az 2 kişi kaydedildiyse model açılışta otomatik eğitilir
            if (_analyzer!.Recognizer.GetSampleCounts().Count(pair => pair.Value > 0) >= 2)
            {
                await TrainModelAsync(showSuccessMessage: false);
            }
            else
            {
                SetStatus("Hazır. Kamerayı başlatın veya bir görüntü seçin.");
            }
        }

        private void BtnStartCamera_Click(object? sender, EventArgs e)
        {
            try
            {
                _currentImage?.Dispose();
                _currentImage = null;
                _camera.Start();
                SetStatus("Kamera açıldı. Yüzler gerçek zamanlı olarak algılanıyor.");
            }
            catch (FaceAppException ex)
            {
                ShowError(ex.Message, "Kamera Hatası");
            }
            UpdateUi();
        }

        private void StopCamera()
        {
            _camera.Stop();
            Interlocked.Exchange(ref _samplesRemaining, 0);
            SetStatus("Kamera durduruldu.");
            UpdateUi();
        }

        // Kameradan gelen her kare (arka plan iş parçacığında çalışır)
        private void Camera_FrameCaptured(Mat frame)
        {
            if (_analyzer == null || _frameInProgress)
            {
                return; // Arayüz bir önceki kareyi henüz göstermedi; bu kareyi atla
            }

            try
            {
                CollectTrainingSample(frame);

                if (_saveFacesRequested)
                {
                    _saveFacesRequested = false;
                    int saved = _analyzer.SaveDetectedFaces(frame, DetectedFacesFolder);
                    RunOnUi(() => OnFacesSaved(saved));
                }

                List<FaceResult> results = _analyzer.Analyze(frame);
                Bitmap bitmap = CreateDisplayImage(frame, results);

                _frameInProgress = true;
                RunOnUi(() =>
                {
                    ShowFrame(bitmap, results);
                    _frameInProgress = false;
                });
            }
            catch (Exception ex) when (ex is FaceAppException || ex is OpenCVException || ex is IOException || ex is UnauthorizedAccessException)
            {
                RunOnUi(() =>
                {
                    StopCamera();
                    ShowError("Görüntü işlenirken hata oluştu:\n\n" + ex.Message, "Hata");
                });
            }
        }

        // Örnek toplama açıksa birkaç karede bir en büyük yüzü kaydeder (farklı açılar için)
        private void CollectTrainingSample(Mat frame)
        {
            if (Volatile.Read(ref _samplesRemaining) <= 0 || ++_frameCounter % 4 != 0)
            {
                return;
            }

            if (_analyzer!.SaveTrainingSample(frame, _sampleLabel))
            {
                int remaining = Interlocked.Decrement(ref _samplesRemaining);
                RunOnUi(() => OnSampleSaved(remaining));
            }
        }

        private void BtnSelectImage_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Görüntü Seç",
                Filter = "Resim dosyaları (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            if (_camera.IsRunning)
            {
                StopCamera();
            }

            Mat image = Cv2.ImRead(dialog.FileName, ImreadModes.Color);
            if (image.Empty())
            {
                image.Dispose();
                ShowError("Görüntü dosyası okunamadı. Dosya bozuk veya desteklenmeyen bir formatta olabilir.", "Görüntü Hatası");
                return;
            }

            _currentImage?.Dispose();
            _currentImage = image;
            ProcessCurrentImage();
            SetStatus("Görüntü yüklendi: " + Path.GetFileName(dialog.FileName));
            UpdateUi();
        }

        // Resim modunda seçili görüntüyü yeniden analiz eder (ör. model eğitildikten sonra)
        private void ProcessCurrentImage()
        {
            if (_currentImage == null || _analyzer == null)
            {
                return;
            }

            try
            {
                List<FaceResult> results = _analyzer.Analyze(_currentImage);
                Bitmap bitmap = CreateDisplayImage(_currentImage, results);
                ShowFrame(bitmap, results);
            }
            catch (OpenCVException ex)
            {
                ShowError("Görüntü işlenemedi:\n\n" + ex.Message, "Hata");
            }
        }

        private void BtnSaveFaces_Click(object? sender, EventArgs e)
        {
            if (_camera.IsRunning)
            {
                _saveFacesRequested = true; // Bir sonraki karede kaydedilir
                return;
            }

            if (_currentImage != null && _analyzer != null)
            {
                try
                {
                    OnFacesSaved(_analyzer.SaveDetectedFaces(_currentImage, DetectedFacesFolder));
                }
                catch (Exception ex) when (ex is FaceAppException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShowError(ex.Message, "Kaydetme Hatası");
                }
            }
        }

        private void BtnAddSamples_Click(object? sender, EventArgs e)
        {
            string name = CleanName(txtPersonName.Text);
            if (name.Length < 2)
            {
                ShowError("Önce en az 2 karakterlik bir kişi adı (etiket) yazın.", "Kişi Adı");
                return;
            }

            // Resim modunda: seçili görüntüdeki en büyük yüzü tek örnek olarak ekle
            if (!_camera.IsRunning)
            {
                AddSampleFromImage(name);
                return;
            }

            _sampleLabel = name;
            _frameCounter = 0;
            prgSamples.Value = 0;
            Interlocked.Exchange(ref _samplesRemaining, SamplesPerPerson);
            SetStatus($"\"{name}\" için örnek toplanıyor... Kameraya bakın ve başınızı hafifçe çevirin.");
            UpdateUi();
        }

        private void AddSampleFromImage(string name)
        {
            if (_currentImage == null || _analyzer == null)
            {
                ShowError("Örnek eklemek için kamerayı başlatın veya içinde yüz olan bir görüntü seçin.", "Örnek Ekle");
                return;
            }

            try
            {
                if (_analyzer.SaveTrainingSample(_currentImage, name))
                {
                    SetStatus($"Seçili görüntüden \"{name}\" için 1 örnek eklendi.");
                    RefreshLabels();
                }
                else
                {
                    ShowError("Seçili görüntüde yüz bulunamadı.", "Örnek Ekle");
                }
            }
            catch (Exception ex) when (ex is FaceAppException || ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowError(ex.Message, "Kaydetme Hatası");
            }
        }

        private void BtnDeleteLabel_Click(object? sender, EventArgs e)
        {
            if (_analyzer == null || lstLabels.SelectedItem is not LabelItem item)
            {
                return;
            }

            DialogResult answer = MessageBox.Show(this,
                $"\"{item.Name}\" etiketine ait {item.Count} örnek silinecek. Emin misiniz?",
                "Etiketi Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            try
            {
                _analyzer.Recognizer.DeleteLabel(item.Name);
                RefreshLabels();
                SetStatus($"\"{item.Name}\" silindi. Değişikliğin uygulanması için modeli yeniden eğitin.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowError("Etiket silinemedi:\n\n" + ex.Message, "Silme Hatası");
            }
        }

        private async void BtnTrain_Click(object? sender, EventArgs e)
        {
            await TrainModelAsync(showSuccessMessage: true);
        }

        private async Task TrainModelAsync(bool showSuccessMessage)
        {
            if (_analyzer == null)
            {
                return;
            }

            btnTrain.Enabled = false;
            UpdateButtonColors();
            SetStatus("Model eğitiliyor...");

            try
            {
                int sampleCount = await Task.Run(() => _analyzer.Recognizer.Train());
                string people = string.Join(", ", _analyzer.Recognizer.TrainedLabels);
                SetStatus($"Model eğitildi: {sampleCount} örnek ({people}).");
                if (showSuccessMessage)
                {
                    MessageBox.Show(this, $"Model {sampleCount} örnekle eğitildi.\nTanınan kişiler: {people}",
                        "Eğitim Tamamlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                ProcessCurrentImage();
            }
            catch (FaceAppException ex)
            {
                SetStatus("Model eğitilemedi.");
                if (showSuccessMessage)
                {
                    ShowError(ex.Message, "Eğitim Hatası");
                }
            }
            catch (OpenCVException ex)
            {
                SetStatus("Model eğitilemedi.");
                ShowError("Model eğitilirken OpenCV hatası oluştu:\n\n" + ex.Message, "Eğitim Hatası");
            }
            finally
            {
                UpdateUi();
            }
        }

        // ---------------- YARDIMCI METOTLAR ----------------

        private void OnSampleSaved(int remaining)
        {
            prgSamples.Value = SamplesPerPerson - Math.Max(0, remaining);
            if (remaining <= 0)
            {
                RefreshLabels();
                SetStatus($"\"{_sampleLabel}\" için {SamplesPerPerson} örnek eklendi. En az 2 kişi olduğunda \"Modeli Eğit\"e basın.");
            }
            UpdateUi();
        }

        private void OnFacesSaved(int count)
        {
            SetStatus(count > 0
                ? $"{count} yüz kaydedildi: {DetectedFacesFolder}"
                : "Kaydedilecek yüz bulunamadı.");
        }

        // Ekranda gösterilecek resmi hazırlar: gizlilik modunda yüzler pikselleştirilir, sonra kutular çizilir.
        // (Tanıma ve eğitim her zaman orijinal görüntüyle yapılır; pikselleştirme sadece ekran içindir.)
        private Bitmap CreateDisplayImage(Mat frame, List<FaceResult> results)
        {
            Bitmap bitmap;
            if (_privacyMode && results.Count > 0)
            {
                using Mat display = frame.Clone();
                foreach (FaceResult result in results)
                {
                    PixelateRegion(display, result.Area);
                }
                bitmap = display.ToBitmap();
            }
            else
            {
                bitmap = frame.ToBitmap();
            }

            DrawResults(bitmap, results);
            return bitmap;
        }

        // Verilen bölgeyi 10x10 büyük karelere bölerek tanınmaz hale getirir
        private static void PixelateRegion(Mat image, Rectangle area)
        {
            Rect region = new Rect(area.X, area.Y, area.Width, area.Height).Intersect(new Rect(0, 0, image.Width, image.Height));
            if (region.Width < 2 || region.Height < 2)
            {
                return;
            }

            using Mat face = new Mat(image, region);
            using Mat tiny = new Mat();
            Cv2.Resize(face, tiny, new OpenCvSharp.Size(10, 10), 0, 0, InterpolationFlags.Area);
            Cv2.Resize(tiny, face, face.Size(), 0, 0, InterpolationFlags.Nearest);
        }

        // Yüzlerin etrafına dikdörtgen ve etiket çizer (Türkçe karakterler için GDI+ kullanılır)
        private static void DrawResults(Bitmap bitmap, List<FaceResult> results)
        {
            using Graphics g = Graphics.FromImage(bitmap);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float fontSize = Math.Max(10, bitmap.Width / 60f);
            using Font font = new Font("Segoe UI", fontSize, FontStyle.Bold);

            foreach (FaceResult result in results)
            {
                Color color = result.IsKnown ? GreenColor : OrangeColor;
                using Pen pen = new Pen(color, Math.Max(2, bitmap.Width / 250f));
                g.DrawRectangle(pen, result.Area);

                SizeF textSize = g.MeasureString(result.Caption, font);
                float textTop = Math.Max(0, result.Area.Top - textSize.Height - 2);
                using SolidBrush background = new SolidBrush(color);
                g.FillRectangle(background, result.Area.Left, textTop, textSize.Width + 6, textSize.Height);
                g.DrawString(result.Caption, font, Brushes.White, result.Area.Left + 3, textTop);
            }
        }

        private void ShowFrame(Bitmap bitmap, List<FaceResult> results)
        {
            Image? old = picView.Image;
            picView.Image = bitmap;
            old?.Dispose();

            lstFaces.BeginUpdate();
            lstFaces.Items.Clear();
            for (int i = 0; i < results.Count; i++)
            {
                lstFaces.Items.Add($"{i + 1}. {results[i]}");
            }
            lstFaces.EndUpdate();
            lblFaceCount.Text = results.Count == 0 ? "Yüz algılanmadı" : $"{results.Count} yüz algılandı";
            lblFaceCount.ForeColor = results.Count == 0 ? GrayColor : GreenColor;
        }

        // Kayıtlı kişileri ve örnek sayılarını listeler
        private void RefreshLabels()
        {
            lstLabels.Items.Clear();
            if (_analyzer == null)
            {
                return;
            }

            foreach (KeyValuePair<string, int> pair in _analyzer.Recognizer.GetSampleCounts())
            {
                lstLabels.Items.Add(new LabelItem(pair.Key, pair.Value));
            }
            UpdateUi();
        }

        private void UpdateUi()
        {
            bool ready = _analyzer != null;
            bool cameraOn = _camera.IsRunning;
            bool collecting = Volatile.Read(ref _samplesRemaining) > 0;

            btnStartCamera.Enabled = ready && !cameraOn;
            btnStopCamera.Enabled = cameraOn;
            btnSelectImage.Enabled = ready && !collecting;
            btnSaveFaces.Enabled = ready && (cameraOn || _currentImage != null);
            btnOpenFolder.Enabled = ready;
            btnAddSamples.Enabled = ready && !collecting && (cameraOn || _currentImage != null);
            btnDeleteLabel.Enabled = ready && !collecting && lstLabels.SelectedItem != null;
            btnTrain.Enabled = ready && !collecting && lstLabels.Items.Count >= 2;
            txtPersonName.Enabled = ready && !collecting;
            UpdateButtonColors();

            // Model durumu
            if (!ready)
            {
                lblModel.Text = "Yüz algılama modeli yüklenemedi.";
                lblModel.ForeColor = RedColor;
            }
            else if (_analyzer!.Recognizer.IsTrained)
            {
                lblModel.Text = "Model eğitildi: " + string.Join(", ", _analyzer.Recognizer.TrainedLabels);
                lblModel.ForeColor = GreenColor;
            }
            else
            {
                lblModel.Text = "Model eğitilmedi. En az 2 kişi için örnek ekleyip \"Modeli Eğit\"e basın.";
                lblModel.ForeColor = OrangeColor;
            }

            // Başlıktaki mod göstergesi
            if (collecting)
            {
                lblMode.Text = $"● ÖRNEK TOPLANIYOR ({SamplesPerPerson - _samplesRemaining}/{SamplesPerPerson})";
                lblMode.ForeColor = OrangeColor;
            }
            else if (cameraOn)
            {
                lblMode.Text = "● KAMERA AÇIK";
                lblMode.ForeColor = Color.FromArgb(46, 204, 113);
            }
            else if (_currentImage != null)
            {
                lblMode.Text = "● RESİM MODU";
                lblMode.ForeColor = Color.FromArgb(93, 173, 226);
            }
            else
            {
                lblMode.Text = "● KAMERA KAPALI";
                lblMode.ForeColor = Color.Gainsboro;
            }
        }

        private void UpdateButtonColors()
        {
            foreach (Button button in new[] { btnStartCamera, btnStopCamera, btnSelectImage, btnSaveFaces,
                                              btnOpenFolder, btnAddSamples, btnDeleteLabel, btnTrain })
            {
                button.BackColor = button.Enabled ? (Color)button.Tag! : DisabledColor;
            }
        }

        // Kişi adını klasör adı olarak kullanılabilir hale getirir
        private static string CleanName(string text)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            return new string(text.Trim().Where(c => !invalid.Contains(c)).ToArray()).Trim();
        }

        private void OpenFolder(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                ShowError("Klasör açılamadı:\n\n" + ex.Message, "Hata");
            }
        }

        private void SetStatus(string text)
        {
            lblStatus.Text = text;
        }

        // Kamera olayları arka plan iş parçacığından gelir; arayüzü ana iş parçacığında güncelle
        private void RunOnUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }

        private void ShowError(string message, string title)
        {
            MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // Etiket listesinde gösterilen öğe: "Nisanur (20 örnek)"
        private sealed class LabelItem
        {
            public string Name { get; }
            public int Count { get; }

            public LabelItem(string name, int count)
            {
                Name = name;
                Count = count;
            }

            public override string ToString() => $"{Name}  ({Count} örnek)";
        }
    }
}
