namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackAttachmentUploadDto
    {
        public List<FeedbackAttachmentFileDto> Documents { get; set; }
            = new List<FeedbackAttachmentFileDto>();
    }

    public class FeedbackAttachmentFileDto
    {
        public string? DocumentName { get; set; }

        public byte[]? DocumentData { get; set; }

        public string? DocumentType { get; set; }
    }
}