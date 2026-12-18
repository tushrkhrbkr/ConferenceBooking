
using ConferenceBooking.Web.Models.Feedback;
using FastReport;
using FastReport.Export.Pdf;
using System.Data;
using System.Text.Json;

namespace ConferenceBooking.Web.Service
{
    public class FeedbackReportGenerator
    {
        public byte[] GeneratePdf(
            FeedbackReportData model,
            string templatePath)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            if (!File.Exists(templatePath))
                throw new FileNotFoundException(
                    "Feedback report template was not found.",
                    templatePath);

            var dataSet = BuildDataSet(model);

            using var report = new Report();

            report.Load(templatePath);

            report.RegisterData(dataSet, "Data");

            report.GetDataSource("Feedback")!.Enabled = true;
            report.GetDataSource("StatusHistory")!.Enabled = true;
            var auditHistorySource = report.GetDataSource("AuditHistory");

            if (auditHistorySource != null)
            {
                auditHistorySource.Enabled = true;
            }
            report.GetDataSource("Attachments")!.Enabled = true;

            report.DoublePass = true;
            report.Prepare();

            using var stream = new MemoryStream();
            using var pdfExport = new PDFExport();

            report.Export(pdfExport, stream);

            return stream.ToArray();
        }

        private static DataSet BuildDataSet(FeedbackReportData model)
        {
            var dataSet = new DataSet("Data");

            var submission = model.MonitorSubmission;

            var feedbackNumber =
                submission?.FeedbackNumber ?? model.Submission.FeedbackNumber;

            var applicationName =
                submission?.ApplicationName ?? model.Submission.ApplicationName;

            var moduleName =
                submission?.ModuleName ?? model.Submission.ModuleName ?? "-";

            var subject =
                submission?.Subject ?? model.Submission.Subject;

            var description =
                submission?.Description ?? model.Submission.Description;

            var submittedByName =
                submission?.SubmittedByName ?? model.Submission.SubmittedByName
                ?? model.SubmittedByName;

            var designation =
                submission?.Designation ?? model.Submission.Designation
                ?? model.Designation;

            var emailAddress =
                DisplayValue(submission?.EmailAddress ?? model.Submission.EmailAddress
                    ?? model.EmailAddress);

            var mobileNumber =
                DisplayValue(submission?.MobileNumber ?? model.Submission.MobileNumber
                    ?? model.MobileNumber);

            var submittedAtUtc =
                submission?.SubmittedAtUtc ?? model.Submission.SubmittedAtUtc;

            var currentStatus =
                submission?.CurrentStatus ?? model.Submission.CurrentStatus;

            var feedbackCategory =
                submission?.FeedbackCategory ?? model.Submission.FeedbackCategory ?? "-";

            var feedbackTable = new DataTable("Feedback");

            feedbackTable.Columns.Add("FeedbackNumber", typeof(string));
            feedbackTable.Columns.Add("ApplicationName", typeof(string));
            feedbackTable.Columns.Add("ModuleName", typeof(string));
            feedbackTable.Columns.Add("Subject", typeof(string));
            feedbackTable.Columns.Add("Description", typeof(string));
            feedbackTable.Columns.Add("SubmittedByName", typeof(string));
            feedbackTable.Columns.Add("Designation", typeof(string));
            feedbackTable.Columns.Add("EmailAddress", typeof(string));
            feedbackTable.Columns.Add("MobileNumber", typeof(string));
            feedbackTable.Columns.Add("SubmittedAt", typeof(string));
            feedbackTable.Columns.Add("CurrentStatus", typeof(string));
            feedbackTable.Columns.Add("FeedbackCategory", typeof(string));
            
            feedbackTable.Rows.Add(
                feedbackNumber,
                applicationName,
                moduleName,
                subject,
                description,
                submittedByName,
                designation,
                emailAddress,
                mobileNumber,
                submittedAtUtc.ToLocalTime().ToString("dd-MMM-yyyy HH:mm"),
                currentStatus,
                feedbackCategory
            );

            dataSet.Tables.Add(feedbackTable);

            var statusTable = new DataTable("StatusHistory");

            statusTable.Columns.Add("ActionAt", typeof(string));
            statusTable.Columns.Add("PreviousStatus", typeof(string));
            statusTable.Columns.Add("NewStatus", typeof(string));
            statusTable.Columns.Add("Remarks", typeof(string));
            statusTable.Columns.Add("ActionBy", typeof(string));

            foreach (var item in model.History.StatusHistory
                         .OrderBy(x => x.ActionAtUtc))
            {
                statusTable.Rows.Add(
                    item.ActionAtUtc.ToLocalTime().ToString("dd-MMM-yyyy HH:mm"),
                    item.PreviousStatus ?? "-",
                    item.NewStatus,
                    item.ActionRemarks ?? "-",
                    item.ActionByName ?? item.ActionByUserId ?? "-"
                );
            }

            if (statusTable.Rows.Count == 0)
            {
                statusTable.Rows.Add(
                    "No status history available.",
                    "",
                    "",
                    "",
                    ""
                );
            }

            dataSet.Tables.Add(statusTable);

            var auditTable = new DataTable("AuditHistory");

            auditTable.Columns.Add("ActionAt", typeof(string));
            auditTable.Columns.Add("ActionType", typeof(string));
            auditTable.Columns.Add("ActionBy", typeof(string));
            auditTable.Columns.Add("OldValues", typeof(string));
            auditTable.Columns.Add("NewValues", typeof(string));

            foreach (var item in model.History.AuditHistory
                         .OrderBy(x => x.ActionAtUtc))
            {
                auditTable.Rows.Add(
                    item.ActionAtUtc.ToLocalTime().ToString("dd-MMM-yyyy HH:mm"),
                    item.ActionType,
                    item.ActionByName ?? item.ActionByUserId ?? "-",
                    FormatJson(item.OldValuesJson),
                    FormatJson(item.NewValuesJson)
                );
            }

            if (auditTable.Rows.Count == 0)
            {
                auditTable.Rows.Add(
                    "No audit history available.",
                    "",
                    "",
                    "",
                    ""
                );
            }

            dataSet.Tables.Add(auditTable);

            var attachmentTable = new DataTable("Attachments");

            attachmentTable.Columns.Add("DocumentName", typeof(string));
            attachmentTable.Columns.Add("DocumentType", typeof(string));
            attachmentTable.Columns.Add("UploadedOn", typeof(string));

            foreach (var item in model.Attachments)
            {
                attachmentTable.Rows.Add(
                    DisplayValue(item.DocumentName),
                    DisplayValue(item.DocumentType),
                    item.UploadedOn?.ToLocalTime()
                        .ToString("dd-MMM-yyyy HH:mm") ?? "Not available"
                );
            }

            if (attachmentTable.Rows.Count == 0)
            {
                attachmentTable.Rows.Add(
                    "No attachments available.",
                    "",
                    ""
                );
            }

            dataSet.Tables.Add(attachmentTable);

            return dataSet;
        }

        private static string FormatJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return "Not available";

            try
            {
                using var document = JsonDocument.Parse(json);

                return JsonSerializer.Serialize(
                    document.RootElement,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
            }
            catch (JsonException)
            {
                // Preserve the original value if it is not valid JSON.
                return json;
            }
        }

        private static string DisplayValue(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? "Not provided"
                : value.Trim();
        }
    }
}
