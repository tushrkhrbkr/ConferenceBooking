using Microsoft.AspNetCore.Mvc.Rendering;

namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorDashboardVm
    {
        public FeedbackDashboardSummaryDto Summary { get; set; } = new();

        public List<FeedbackMonitorSubmissionDto> Submissions { get; set; }
            = new();

        public List<SelectListItem> Applications { get; set; } = new();

        public int? FeedbackApplicationId { get; set; }
        public string? Status { get; set; }
        public string? Category { get; set; }
        public string? SearchTerm { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
    }
}