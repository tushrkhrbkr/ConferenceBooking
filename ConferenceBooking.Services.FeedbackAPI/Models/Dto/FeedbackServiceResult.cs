namespace ConferenceBooking.Services.FeedbackAPI.Models.Dto
{
    public class FeedbackServiceResult<T>
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
        public T? Data { get; set; }

        public static FeedbackServiceResult<T> Success(
            T? data,
            string message = "Operation completed successfully.")
        {
            return new FeedbackServiceResult<T>
            {
                IsSuccess = true,
                Message = message,
                Data = data
            };
        }

        public static FeedbackServiceResult<T> Failure(
            string message)
        {
            return new FeedbackServiceResult<T>
            {
                IsSuccess = false,
                Message = message,
                Data = default
            };
        }
    }
}