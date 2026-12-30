using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Application.Commands;

/// <summary>Reads a source. It adds nothing to the Journal and changes no state (R24.1, R24.2, R24.4).</summary>
public sealed record InspectSource(CommandId Id, SessionToken Session, EntityId Source) : ICommand;

/// <summary>
/// Preserves a source by photograph, copy or securing (R24.1, R25.1). <paramref name="By"/> is the responsible person. <paramref name="Area"/> names an
/// authored capture area for a partial photograph (R24.3). Without it a photograph captures the whole content, where the source allows that.
/// </summary>
public sealed record Acquire(CommandId Id, SessionToken Session, EntityId Source, AcquisitionMethod Method, Reference<PersonKind> By, CaptureAreaId? Area = null) : ICommand;

public sealed record AddNote(CommandId Id, SessionToken Session, string Text, IReadOnlyList<RecordId> Links) : ICommand;

public sealed record EditNote(CommandId Id, SessionToken Session, NoteId Note, string Text, IReadOnlyList<RecordId> Links) : ICommand;

public sealed record DeleteNote(CommandId Id, SessionToken Session, NoteId Note) : ICommand;

/// <summary>Presents an acquired record to a character. It changes no objective fact and no statement, and stores no interpretation (R9.2, R9.4, R9.6, R9.9).</summary>
public sealed record PresentRecord(CommandId Id, SessionToken Session, RecordId Record, Reference<PersonKind> To) : ICommand;

/// <summary>
/// Presents a statement that the Player has legitimately heard or acquired (<see cref="PlayerKnownStatements"/>) to a character. It changes no objective
/// fact and no statement (R9.2, R9.4, R9.9). A statement that is not known to the Player is rejected like one that does not exist.
/// </summary>
public sealed record PresentStatement(CommandId Id, SessionToken Session, StatementId Statement, Reference<PersonKind> To) : ICommand;

/// <summary>
/// Explicitly acquires a police archive entry as an authorised copy (R28.3, R28.16, ID 9.4). The entry is opened at the present time under the present permissions, so an
/// entry that does not exist, is not available in this Case and timeline, or is not authorised is rejected with the same <see cref="RejectionReason.NotAvailable"/>
/// (R28.15). The acquired record keeps the original archive identity. Reading or opening an entry never acquires it (R28.3). Missing locked archive content is rejected with the same
/// <see cref="RejectionReason.NotAvailable"/> and no state change, and its cause goes to <see cref="ICommandDiagnostics"/>; nothing is substituted (Owner decision 6, 2026-12-30).
/// <para>
/// <paramref name="ConsultedAt"/> is the place where the Player legitimately consulted the archive. The <b>caller supplies it from the consultation context</b>. No code in the
/// application or the core defaults or invents a location (Owner decision 5, 2026-12-30); a missing one is an invalid request. Spatial checks: task 7.1. Copy is the approved
/// acquisition method; repeated acquisition may create separate records, which are not independent support (task 2.28). The separate reference acquisition of R28.3 is task 7.6.
/// </para>
/// </summary>
public sealed record AcquireArchiveRecord(CommandId Id, SessionToken Session, ArchiveEntryId Entry, EntityId ConsultedAt, Reference<PersonKind> By) : ICommand;

internal sealed class AcquireArchiveRecordHandler : ICommandHandler<AcquireArchiveRecord>
{
    public CommandResult Handle(AcquireArchiveRecord command, ISessionMutator session)
    {
        if (command.Entry is null || command.ConsultedAt is null || command.By is null)
        {
            session.Reject(command.Id, nameof(AcquireArchiveRecord), "Entry, location or responsible person missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var document = session.OpenArchiveDocument(command.Id, nameof(AcquireArchiveRecord), command.Entry);
        if (document is null)
        {
            session.Reject(command.Id, nameof(AcquireArchiveRecord), $"Archive entry {command.Entry} is unknown, not available or not authorised now, or the session has no archive.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        var result = session.Investigation.AcquireArchiveDocument(document, command.ConsultedAt, command.By, session.Now, session.NewRecordId);
        if (result.IsAcquired)
        {
            return CommandResult.Accepted([new DomainEvent.RecordAcquired(result.Record!.Id, null, result.Record.Method)]);
        }

        session.Reject(command.Id, nameof(AcquireArchiveRecord), result.Outcome.ToString());
        return CommandResult.Rejected(RejectionReason.NotAvailable);
    }
}

internal sealed class InspectSourceHandler : ICommandHandler<InspectSource>
{
    public CommandResult Handle(InspectSource command, ISessionMutator session)
    {
        var text = session.Investigation.Read(command.Source, session.Now);
        if (text is null)
        {
            session.Reject(command.Id, nameof(InspectSource), $"Source {command.Source} is unknown, not accessible or has no content now.");
            return CommandResult.Rejected(RejectionReason.NotAvailable);
        }

        return CommandResult.Accepted(output: new CommandOutput.SourceReading(command.Source, text));
    }
}

internal sealed class AcquireHandler : ICommandHandler<Acquire>
{
    public CommandResult Handle(Acquire command, ISessionMutator session)
    {
        if (!Enum.IsDefined(command.Method))
        {
            session.Reject(command.Id, nameof(Acquire), "Unknown acquisition method.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var result = session.Investigation.Acquire(command.Source, command.Method, command.By, session.Now, session.NewRecordId, command.Area);
        if (result.IsAcquired)
        {
            return CommandResult.Accepted([new DomainEvent.RecordAcquired(result.Record!.Id, result.Record.OriginalSource, result.Record.Method)]);
        }

        session.Reject(command.Id, nameof(Acquire), $"{result.Outcome} for source {command.Source}.");
        return CommandResult.Rejected(result.Outcome switch
        {
            AcquireOutcome.MethodNotOffered => RejectionReason.NotPossible,
            AcquireOutcome.AlreadySecured => RejectionReason.AlreadyDone,
            _ => RejectionReason.NotAvailable,
        });
    }
}

internal sealed class AddNoteHandler : ICommandHandler<AddNote>
{
    public CommandResult Handle(AddNote command, ISessionMutator session)
    {
        if (command.Text is null || command.Links is null)
        {
            session.Reject(command.Id, nameof(AddNote), "Text or links missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        // The id is allocated only after the note is known to be valid, so a rejected command consumes nothing.
        if (string.IsNullOrWhiteSpace(command.Text) || command.Links.Any(l => l is null || session.Investigation.FindRecord(l) is null))
        {
            session.Reject(command.Id, nameof(AddNote), "Empty text or a link to an unknown record.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var id = session.NewNoteId();
        var outcome = session.Investigation.AddNote(id, command.Text, command.Links);
        return outcome == NoteOutcome.Done
            ? CommandResult.Accepted([new DomainEvent.NoteAdded(id)])
            : Reject(command.Id, session, outcome);
    }

    private static CommandResult Reject(CommandId id, ISessionMutator session, NoteOutcome outcome)
    {
        session.Reject(id, nameof(AddNote), outcome.ToString());
        return CommandResult.Rejected(RejectionReason.InvalidRequest);
    }
}

internal sealed class EditNoteHandler : ICommandHandler<EditNote>
{
    public CommandResult Handle(EditNote command, ISessionMutator session)
    {
        if (command.Note is null || command.Text is null || command.Links is null || command.Links.Any(l => l is null))
        {
            session.Reject(command.Id, nameof(EditNote), "Note, text or links missing.");
            return CommandResult.Rejected(RejectionReason.InvalidRequest);
        }

        var outcome = session.Investigation.EditNote(command.Note, command.Text, command.Links);
        if (outcome == NoteOutcome.Done)
        {
            return CommandResult.Accepted([new DomainEvent.NoteEdited(command.Note)]);
        }

        session.Reject(command.Id, nameof(EditNote), outcome.ToString());
        return CommandResult.Rejected(outcome == NoteOutcome.UnknownNote ? RejectionReason.NotAvailable : RejectionReason.InvalidRequest);
    }
}

internal sealed class DeleteNoteHandler : ICommandHandler<DeleteNote>
{
    public CommandResult Handle(DeleteNote command, ISessionMutator session)
    {
        if (command.Note is not null && session.Investigation.DeleteNote(command.Note) == NoteOutcome.Done)
        {
            return CommandResult.Accepted([new DomainEvent.NoteDeleted(command.Note)]);
        }

        session.Reject(command.Id, nameof(DeleteNote), "Unknown note.");
        return CommandResult.Rejected(RejectionReason.NotAvailable);
    }
}

internal sealed class PresentRecordHandler : ICommandHandler<PresentRecord>
{
    public CommandResult Handle(PresentRecord command, ISessionMutator session)
    {
        if (command.Record is not null && command.To is not null
            && session.Investigation.RecordPresentation(command.Record, command.To, session.Now))
        {
            return CommandResult.Accepted([new DomainEvent.RecordPresented(command.Record, command.To)]);
        }

        session.Reject(command.Id, nameof(PresentRecord), "Unknown record or missing recipient.");
        return CommandResult.Rejected(RejectionReason.NotAvailable);
    }
}

internal sealed class PresentStatementHandler : ICommandHandler<PresentStatement>
{
    public CommandResult Handle(PresentStatement command, ISessionMutator session)
    {
        if (command.Statement is not null && command.To is not null && session.FindPresentableStatement(command.Statement) is not null)
        {
            session.Investigation.RecordStatementPresentation(command.Statement, command.To, session.Now);
            return CommandResult.Accepted([new DomainEvent.StatementPresented(command.Statement, command.To)]);
        }

        session.Reject(command.Id, nameof(PresentStatement), "Unknown statement, statement not known to the Player, or missing recipient.");
        return CommandResult.Rejected(RejectionReason.NotAvailable);
    }
}
