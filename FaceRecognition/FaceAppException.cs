namespace FaceRecognition
{
    // Kamera, model ve dosya işlemlerinde oluşan ve kullanıcıya anlaşılır mesajla gösterilecek hatalar
    public class FaceAppException : Exception
    {
        public FaceAppException(string message) : base(message)
        {
        }

        public FaceAppException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}