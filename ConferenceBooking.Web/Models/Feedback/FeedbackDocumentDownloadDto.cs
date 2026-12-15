namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackDocumentDownloadDto
    {
        public Guid DocumentID { get; set; }
        public string? DocumentName { get; set; }
        public string? DocumentType { get; set; }
        public byte[]? DocumentData { get; set; }
    }
}