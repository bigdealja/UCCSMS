namespace SMS.Domain.Enums;

public enum ThesisLevel { Masters, MPhil, Doctoral }

/// <summary>Lifecycle of a research thesis/dissertation from proposal to examination outcome.</summary>
public enum ThesisStatus { Proposed, Approved, InProgress, SubmittedForExamination, UnderExamination, RevisionsRequired, Passed, Failed, Withdrawn }

public enum SupervisionRole { Primary, CoSupervisor }

public enum MilestoneStatus { Pending, Completed }

/// <summary>Outcome of a thesis defense / viva voce.</summary>
public enum DefenseOutcome { Scheduled, Passed, PassedWithMinorRevisions, PassedWithMajorRevisions, Failed, Deferred }
