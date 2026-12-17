
using System.Data;
using ConferenceBooking.Web.Models.Feedback;
using FastReport;
using FastReport.Export.Pdf;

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
            report.GetDataSource("AuditHistory")!.Enabled = true;
            report.GetDataSource("Attachments")!.Enabled = true;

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
                submission?.FeedbackNumber ?? model.Submission.FeedbackNumber,
                submission?.ApplicationName ?? model.Submission.ApplicationName,
                submission?.ModuleName ?? model.Submission.ModuleName ?? "-",
                submission?.Subject ?? model.Submission.Subject,
                submission?.Description ?? model.Submission.Description,
                submission?.SubmittedByName ?? model.SubmittedByName,
                submission?.Designation ?? model.Designation,
                submission?.EmailAddress ?? model.EmailAddress,
                submission?.MobileNumber ?? model.MobileNumber,
                (submission?.SubmittedAtUtc ?? model.Submission.SubmittedAtUtc)
                    .ToLocalTime().ToString("dd-MMM-yyyy HH:mm"),
                submission?.SubmittedByName ?? model.SubmittedByName,
                submission?.Designation ?? model.Designation,
                submission?.EmailAddress ?? model.EmailAddress,
                submission?.MobileNumber ?? model.MobileNumber,
                submission?.CurrentStatus ?? model.Submission.CurrentStatus,
                submission?.FeedbackCategory ?? model.Submission.FeedbackCategory ?? "-"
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
                    item.OldValuesJson ?? "-",
                    item.NewValuesJson ?? "-"
                );
            }

            dataSet.Tables.Add(auditTable);

            var attachmentTable = new DataTable("Attachments");

            attachmentTable.Columns.Add("DocumentName", typeof(string));
            attachmentTable.Columns.Add("DocumentType", typeof(string));
            attachmentTable.Columns.Add("UploadedBy", typeof(string));
            attachmentTable.Columns.Add("UploadedOn", typeof(string));

            foreach (var item in model.Attachments)
            {
                attachmentTable.Rows.Add(
                    item.DocumentName ?? "-",
                    item.DocumentType ?? "-",
                    item.UploadedBy ?? "-",
                    item.UploadedOn?.ToLocalTime()
                        .ToString("dd-MMM-yyyy HH:mm") ?? "-"
                );
            }

            dataSet.Tables.Add(attachmentTable);

            return dataSet;
        }
    }
}
