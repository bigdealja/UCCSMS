namespace SMS.Domain.Enums;

/// <summary>Lifecycle of an online payment attempt through a hosted gateway.</summary>
public enum PaymentIntentStatus { Created, Pending, Succeeded, Failed, Cancelled }

/// <summary>What an online payment is for (determines how a successful payment is reconciled).</summary>
public enum PaymentPurpose { StudentAccount, Invoice }
