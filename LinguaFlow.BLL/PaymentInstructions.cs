namespace LinguaFlow.BLL
{
    /// <summary>
    /// Where a student sends an e-transfer, shown in the payment email. These are settings ("Payments" in
    /// appsettings.json). The values shipped with the project are clearly fake demo values.
    /// </summary>
    public class PaymentInstructions
    {
        public string SchoolName { get; set; } = "LinguaFlow";

        /// <summary>The address students send the e-transfer to and reply to with their receipt.</summary>
        public string PaymentsEmail { get; set; } = "payments@linguaflow.example";

        public string AccountHolder { get; set; } = "LinguaFlow (demo)";

        public string Institution { get; set; } = "000";

        public string Transit { get; set; } = "00000";

        public string AccountNumber { get; set; } = "0000000";
    }
}
