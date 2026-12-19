using System.Collections.Generic;

namespace ConferenceBooking.Web.Models.Feedback
{
    public class FeedbackApplicationStatisticsVm
    {
        public List<FeedbackApplicationStatisticsDto> Statistics { get; set; }
            = new List<FeedbackApplicationStatisticsDto>();
    }
}