namespace SMS.Domain.Enums;

/// <summary>Kinds of academic-calendar events; the deadline types drive registration/withdrawal windows.</summary>
public enum CalendarEventType { TermStart, TermEnd, AddDropDeadline, WithdrawalDeadline, ExamStart, ExamEnd, Holiday, Other }
