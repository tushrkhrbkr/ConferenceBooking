using System.ComponentModel.DataAnnotations;

namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackConfigurationVm
    {
        public List<FeedbackApplicationLookupDto> Applications { get; set; }
            = new();

        public List<FeedbackModuleLookupDto> Modules { get; set; }
            = new();

        public int? SelectedApplicationId { get; set; }

        public FeedbackApplicationUpsertDto Application { get; set; }
            = new();

        public FeedbackModuleUpsertDto Module { get; set; }
            = new();

        public int? EditApplicationId { get; set; }

        public int? EditModuleId { get; set; }
    }
}