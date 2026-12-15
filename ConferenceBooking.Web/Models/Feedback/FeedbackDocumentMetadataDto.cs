namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackDocumentMetadataDto
    {
        public Guid DocumentID { get; set; }
        public int DocumentAutoID { get; set; }
        public long ReferenceID { get; set; }
        public string? DocumentName { get; set; }
        public string? DocumentType { get; set; }
        public string? UploadedBy { get; set; }
        public DateTime? UploadedOn { get; set; }
        public string? DownloadUrl { get; set; }
    }
}