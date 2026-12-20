namespace SMS.Domain.Enums;

public enum DeliveryChannel { Email, Sms }
/// <summary>Logged = recorded only (no external provider); Sent = delivered to a provider; Failed = error.</summary>
public enum DeliveryStatus { Logged, Sent, Failed }
