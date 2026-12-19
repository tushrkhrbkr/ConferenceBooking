
namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackMonitorAllocationVm
    {
        public List<FeedbackApplicationLookupDto> Applications { get; set; }
            = new();

        public List<FeedbackMonitorAllocationDto> Allocations { get; set; }
            = new();

        public List<FeedbackUserLookupDto> Users { get; set; }
            = new();

        public int? SelectedApplicationId { get; set; }

        public FeedbackMonitorAllocationCreateDto NewAllocation { get; set; }
            = new();

        public bool IncludeInactive { get; set; }
    }
}
