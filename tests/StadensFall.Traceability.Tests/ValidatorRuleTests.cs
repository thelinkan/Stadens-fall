using StadensFall.Traceability;
using Xunit;

namespace StadensFall.Traceability.Tests;

/// <summary>
/// One synthetic fixture per rule of task 1.10. Each test breaks exactly one rule in an otherwise valid plan
/// and asserts the rule code and the precise diagnostic.
/// </summary>
public class ValidatorRuleTests
{
    private static IReadOnlyList<Finding> Validate(PlanInputs inputs) => TraceabilityValidator.Validate(inputs, PlanFixture.Options);

    private static IReadOnlyList<Finding> ValidateTasks(PlanFixture f, Func<string, string> edit)
    {
        var inputs = f.Build();
        return Validate(inputs with { TasksMarkdown = edit(inputs.TasksMarkdown) });
    }

    // ------------------------------------------------------------------ baseline and file format

    [Fact]
    public void Valid_fixture_has_no_findings() => Check.None(new PlanFixture().Validate());

    [Fact]
    public void Crlf_line_endings_and_a_byte_order_mark_are_accepted()
    {
        var inputs = new PlanFixture().Build();
        var crlf = inputs with
        {
            TasksMarkdown = "\uFEFF" + inputs.TasksMarkdown.Replace("\n", "\r\n", StringComparison.Ordinal),
            RoadmapMarkdown = inputs.RoadmapMarkdown.Replace("\n", "\r\n", StringComparison.Ordinal),
            TrackerMarkdown = inputs.TrackerMarkdown!.Replace("\n", "\r\n", StringComparison.Ordinal),
        };
        Check.None(Validate(crlf));
    }

    [Fact]
    public void Tracker_file_check_is_skipped_when_no_tracker_text_is_given()
    {
        var inputs = new PlanFixture().Build() with { TrackerMarkdown = null };
        Check.None(Validate(inputs));
    }

    // ------------------------------------------------------------------ identifiers and structure

    [Fact]
    public void Duplicate_task_identifier_is_reported_with_both_lines()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "[ ] 2.4 [M01-W01]", "[ ] 2.3 [M01-W01]"));
        Check.Has(findings, "ids.duplicate-task", "Task identifier 2.3 is defined more than once");
    }

    [Fact]
    public void Task_line_without_a_work_package_tag_is_malformed()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "[ ] 2.5 [M01-W02] Task 2.5", "[ ] 2.5 Task 2.5"));
        Check.Has(findings, "ids.malformed-task-line", "not a well-formed task or parent line");
    }

    [Fact]
    public void Task_line_with_two_checkboxes_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "Task 2.5", "Task 2.5 [ ]"));
        Check.Only(findings, "ids.checkbox-count", "task 2.5 must carry exactly one checkbox");
    }

    [Fact]
    public void Tag_of_another_milestone_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "2.5 [M01-W02]", "2.5 [M02-W02]"));
        Check.Has(findings, "ids.tag-milestone", "task 2.5 is tagged [M02-W02] but belongs to M01");
    }

    [Fact]
    public void Gap_in_task_numbering_is_reported()
    {
        var f = new PlanFixture();
        f.Tasks.Remove(f["2.6"]);
        f.Order.Remove("2.6");
        Check.Has(f.Validate(), "ids.numbering", "Tasks of parent 2");
    }

    [Fact]
    public void Milestone_without_exactly_one_gate_is_reported()
    {
        var f = new PlanFixture();
        f["2.34"].Kind = "W01";
        Check.Has(f.Validate(), "gates.count", "Milestone M01 must have exactly one gate task, found 0");
    }

    [Fact]
    public void Second_gate_in_a_milestone_is_reported()
    {
        var f = new PlanFixture();
        f["2.33"].Kind = "GATE";
        Check.Has(f.Validate(), "gates.count", "Milestone M01 must have exactly one gate task, found 2");
    }

    [Fact]
    public void Roadmap_work_package_missing_from_the_tasks_is_reported()
    {
        var f = new PlanFixture();
        f.RoadmapExtra.Add("- **M05-W09 \u2014 Extra.** Synthetic.");
        var findings = TraceabilityValidator.Validate(f.Build(), new ValidatorOptions { ExpectedWorkPackageCount = 52, ExpectedPropertyCount = 4 });
        Check.Only(findings, "wp.missing", "Roadmap work package M05-W09 is not the tag of any task");
    }

    [Fact]
    public void Roadmap_work_package_count_other_than_expected_is_reported()
    {
        var findings = TraceabilityValidator.Validate(new PlanFixture().Build(), new ValidatorOptions { ExpectedWorkPackageCount = 98, ExpectedPropertyCount = 4 });
        Check.Only(findings, "wp.count", "defines 51 distinct work-package IDs, expected 98");
    }

    [Fact]
    public void Task_tag_that_the_roadmap_does_not_define_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "2.5 [M01-W02]", "2.5 [M01-W07]"));
        Check.Has(findings, "wp.unknown", "[M01-W07]");
    }

    [Fact]
    public void M16_checkbox_is_reported()
    {
        var f = new PlanFixture();
        f.M16Lines.Add("- [ ] M16-W04 \u2014 Executable by mistake.");
        Check.Only(f.Validate(), "m16.checkbox", "M16 entries must not carry a checkbox");
    }

    [Fact]
    public void M16_task_number_is_reported()
    {
        var f = new PlanFixture();
        f.M16Lines.Add("- 17.1 M16-W04 \u2014 Numbered by mistake.");
        Check.Has(f.Validate(), "m16.task-number", "M16 entries must not carry a task number");
    }

    [Fact]
    public void M16_entry_in_task_prerequisites_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"tasks\": {", "\"tasks\": {\n    \"17.1\": {\"after\": []},"));
        Check.Has(findings, "m16.in-prerequisites", "entry '17.1' for M16");
    }

    [Fact]
    public void M16_entry_in_the_graph_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "{ \"id\": 0, \"tasks\": [\"1.1\"] }", "{ \"id\": 0, \"tasks\": [\"1.1\", \"17.1\"] }"));
        Check.Has(findings, "m16.in-graph", "lists '17.1' for M16");
    }

    [Fact]
    public void Missing_M16_gate_entry_is_reported()
    {
        var f = new PlanFixture();
        f.M16Lines.RemoveAll(l => l.Contains("[M16-GATE]", StringComparison.Ordinal));
        Check.Has(f.Validate(), "gates.m16-missing", "[M16-GATE]");
    }

    // ------------------------------------------------------------------ tracker versus roadmap and task list

    [Fact]
    public void Tracker_predecessors_that_differ_from_the_roadmap_are_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "| M05 | M01, M03 |", "| M05 | M01, M02, M03 |"));
        Check.Has(findings, "tracker.predecessors", "Tracker row M05 lists predecessor gates {M01, M02, M03} but roadmap section 3 lists {M01, M03}");
    }

    [Fact]
    public void Tracker_task_range_that_differs_from_the_task_list_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "2.1 to 2.33", "2.1 to 2.32"));
        Check.Only(findings, "tracker.task-range", "'2.1 to 2.32' but the task list has '2.1 to 2.33'");
    }

    [Fact]
    public void Tracker_preliminary_list_that_differs_from_the_task_marks_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "| 5.1 to 5.9 | 5.1, 5.2 |", "| 5.1 to 5.9 | 5.1 |"));
        Check.Only(findings, "tracker.preliminary", "Tracker row M04 lists Preliminary tasks '5.1'");
    }

    [Fact]
    public void Tracker_gate_that_differs_from_the_gate_task_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "| 2.34 | planned |", "| 2.33 | planned |"));
        Check.Only(findings, "tracker.gate", "lists gate task '2.33' but the [M01-GATE] task is 2.34");
    }

    [Fact]
    public void Tracker_status_outside_the_approved_vocabulary_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "| 4.24 | planned |", "| 4.24 | done |"));
        Check.Has(findings, "tracker.status", "status 'done' is not one of");
    }

    [Fact]
    public void M12_tracker_row_must_note_the_default_release_profile()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "M10 and M11 by default (per the Owner-approved release profile)", "M10 and M11"));
        Check.Only(findings, "tracker.note", "row M12 must note the default release profile");
    }

    [Fact]
    public void M14_tracker_row_must_note_the_pull_forward()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "M09 (features pulled forward when Case 1 needs them)", "M09"));
        Check.Only(findings, "tracker.note", "row M14 must note the pull-forward");
    }

    [Fact]
    public void M15_tracker_row_must_note_the_default_m14_gate_and_owner_approval()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, " only with Owner approval", ""));
        Check.Only(findings, "tracker.note", "row M15 must note the default M14-GATE (15.14) predecessor");
    }

    [Fact]
    public void M16_tracker_row_must_be_not_approved()
    {
        var f = new PlanFixture();
        f.Status["M16"] = "planned";
        f.TrackerFileStatus["M16"] = "planned";
        var findings = f.Validate();
        Check.Has(findings, "trackerfile.m16-status", "must have status 'not approved'");
        Check.Has(findings, "tracker.m16-status", "must have status 'not approved'");
    }

    [Fact]
    public void Missing_tracker_row_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.RemoveLine(t, "| M07 |"));
        Check.Has(findings, "tracker.missing-row", "no row for M07");
    }

    [Fact]
    public void Roadmap_predecessor_change_is_detected_against_the_tracker()
    {
        var inputs = new PlanFixture().Build();
        var roadmap = Check.ReplaceFirst(inputs.RoadmapMarkdown, "| M13 | Milestone 13 | M12, M03 |", "| M13 | Milestone 13 | M12 |");
        Check.Has(Validate(inputs with { RoadmapMarkdown = roadmap }), "tracker.predecessors", "Tracker row M13 lists predecessor gates {M03, M12} but roadmap section 3 lists {M12}");
    }

    [Fact]
    public void Achieved_status_requires_a_checked_gate_task()
    {
        var f = new PlanFixture();
        f.Status["M01"] = "achieved";
        Check.Has(f.Validate(), "tracker.status-checkbox", "'achieved' but its gate task 2.34 is not checked");
    }

    [Fact]
    public void Checked_gate_task_requires_achieved_status()
    {
        var f = new PlanFixture();
        f["2.34"].Box = 'x';
        Check.Has(f.Validate(), "tracker.status-checkbox", "Gate task 2.34 is checked but tracker row M01 has status 'planned'");
    }

    [Fact]
    public void Achieved_milestone_with_checked_gate_is_consistent_in_both_trackers()
    {
        var f = new PlanFixture();
        f["2.34"].Box = 'x';
        f.Status["M01"] = "achieved";
        f.TrackerFileStatus["M01"] = "achieved";
        Check.None(f.Validate());
    }

    // ------------------------------------------------------------------ prerequisites and waves

    [Fact]
    public void Task_without_an_entry_in_task_prerequisites_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.RemoveLine(t, "\"3.2\":"));
        Check.Only(findings, "prereq.missing-entry", "Task 3.2 has no entry in Task Prerequisites");
    }

    [Fact]
    public void Task_listed_twice_in_task_prerequisites_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "    \"3.2\": {\"after\": []},", "    \"3.2\": {\"after\": []},\n    \"3.2\": {\"after\": []},"));
        Check.Only(findings, "prereq.duplicate-entry", "Task 3.2 appears 2 times in Task Prerequisites");
    }

    [Fact]
    public void Entry_for_an_unknown_task_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"tasks\": {", "\"tasks\": {\n    \"3.99\": {\"after\": []},"));
        Check.Only(findings, "prereq.unknown-task", "entry for '3.99'");
    }

    [Fact]
    public void Unknown_prerequisite_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"after\": [\"2.1\"]", "\"after\": [\"9.99\"]"));
        Check.Has(findings, "prereq.unknown-prerequisite", "Task 3.1 lists '9.99' in 'after'");
    }

    [Fact]
    public void Misspelled_json_key_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"uses\":", "\"use\":"));
        Check.Has(findings, "prereq.unknown-field", "task 3.1 has the unknown field 'use'");
    }

    [Fact]
    public void Self_reference_is_reported()
    {
        var f = new PlanFixture();
        f["2.5"].After.Add("2.5");
        Check.Has(f.Validate(), "prereq.self-reference", "Task 2.5 lists itself");
    }

    [Fact]
    public void Gate_map_that_differs_from_the_gate_tasks_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"M01\": \"2.34\"", "\"M01\": \"2.33\""));
        Check.Only(findings, "prereq.gates-mismatch", "maps M01 to 2.33 but the [M01-GATE] task is 2.34");
    }

    [Fact]
    public void Invalid_json_in_task_prerequisites_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "\"pulledForward\": [],", "\"pulledForward\": [,"));
        Check.Has(findings, "prereq.invalid-json", "cannot be parsed");
    }

    [Fact]
    public void Gate_entry_other_than_for_the_m09_and_m12_gates_is_reported()
    {
        var f = new PlanFixture();
        f["2.34"].After.Add("2.33");
        Check.Only(f.Validate(), "prereq.gate-entry", "Gate task 2.34 must not have an entry");
    }

    [Fact]
    public void Task_missing_from_the_graph_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("2.3");
        Check.Has(f.Validate(), "graph.missing-task", "Task 2.3 does not appear in the Task Dependency Graph");
    }

    [Fact]
    public void Task_listed_twice_in_the_graph_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Add("1.1");
        Check.Has(f.Validate(), "graph.duplicate-task", "Task 1.1 appears in more than one place");
    }

    [Fact]
    public void Unknown_task_in_the_graph_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Add("9.99");
        Check.Has(f.Validate(), "graph.unknown-task", "lists '9.99'");
    }

    [Fact]
    public void Non_contiguous_wave_ids_are_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "{ \"id\": 5, ", "{ \"id\": 6, "));
        Check.Has(findings, "graph.wave-ids", "position 5 has id 6");
    }

    [Fact]
    public void Task_not_after_its_prerequisite_is_reported_with_both_waves()
    {
        var f = new PlanFixture();
        f["2.5"].After.Add("2.7");
        var expected = $"Task 2.5 (wave {f.Order.IndexOf("2.5")}) must be in a wave strictly after 2.7 (wave {f.Order.IndexOf("2.7")})";
        Check.Only(f.Validate(), "waves.after-prerequisite", expected);
    }

    [Fact]
    public void Two_tasks_in_the_same_wave_with_a_dependency_are_reported()
    {
        var f = new PlanFixture();
        f["2.5"].After.Add("2.4");
        var inputs = f.Build();
        var graph = Check.ReplaceFirst(inputs.TasksMarkdown, $"\"tasks\": [\"2.4\"] }},", "\"tasks\": [\"2.4\", \"2.5\"] },");
        graph = Check.ReplaceFirst(graph, "\"tasks\": [\"2.5\"] },", "\"tasks\": [] },");
        Check.Only(Validate(inputs with { TasksMarkdown = graph }), "waves.after-prerequisite", "Task 2.5");
    }

    [Fact]
    public void Dependency_cycle_is_reported_with_its_path()
    {
        var f = new PlanFixture();
        f["2.3"].After.Add("2.5");
        f["2.5"].After.Add("2.3");
        Check.Has(f.Validate(), "prereq.cycle", "2.3 -> 2.5 -> 2.3");
    }

    // ------------------------------------------------------------------ gate ordering

    [Fact]
    public void Non_preliminary_task_before_a_predecessor_gate_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("3.1");
        f.Order.Insert(f.Order.IndexOf("2.34"), "3.1");
        Check.Has(f.Validate(), "order.predecessor-gate", "non-preliminary task of M02 must follow the M01 gate 2.34");
    }

    [Fact]
    public void Preliminary_task_may_precede_its_listed_gates()
    {
        var f = new PlanFixture();
        f.Order.Remove("5.1");
        f.Order.Insert(f.Order.IndexOf("2.1"), "5.1");
        Check.None(f.Validate());
    }

    [Fact]
    public void Preliminary_task_before_an_unlisted_predecessor_gate_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("5.1");
        f.Order.Insert(f.Order.IndexOf("1.11"), "5.1");
        Check.Has(f.Validate(), "order.predecessor-gate", "Task 5.1");
    }

    [Fact]
    public void Preliminary_list_that_is_not_a_subset_of_the_predecessor_gates_is_reported()
    {
        var f = new PlanFixture();
        f["5.1"].Preliminary = ["M01", "M09"];
        Check.Only(f.Validate(), "preliminary.not-predecessor", "may precede gate M09, which is not a predecessor gate of M04");
    }

    [Fact]
    public void Preliminary_marker_that_differs_from_task_prerequisites_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "gates: M01, M02).**", "gates: M01).**"));
        Check.Has(findings, "preliminary.mismatch", "Task 5.1");
    }

    [Fact]
    public void Gate_before_a_task_of_its_milestone_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("2.34");
        f.Order.Insert(f.Order.IndexOf("2.30"), "2.34");
        Check.Has(f.Validate(), "order.gate-after-milestone-task", "gate 2.34 must follow every task of M01, including 2.30");
    }

    [Fact]
    public void Gate_before_a_predecessor_gate_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("3.18");
        f.Order.Insert(f.Order.IndexOf("2.34"), "3.18");
        Check.Has(f.Validate(), "order.gate-after-predecessor-gate", "gate 3.18 must follow 2.34, the M01 gate");
    }

    // ------------------------------------------------------------------ pull-forward

    [Fact]
    public void Correct_pull_forward_has_no_findings()
    {
        var f = new PlanFixture();
        f.PullForward("15.1");
        Check.None(f.Validate());
    }

    [Fact]
    public void Correct_pull_forward_of_a_closure_has_no_findings()
    {
        var f = new PlanFixture();
        f["15.2"].After.Add("15.1");
        f.PullForward("15.1", "15.2");
        Check.None(f.Validate());
    }

    [Fact]
    public void Pulled_task_that_is_not_an_m14_task_is_reported()
    {
        var f = new PlanFixture();
        f.Pulled.Add("9.1");
        Check.Has(f.Validate(), "pull.not-m14", "pulledForward lists 9.1, which is not a (non-gate) M14 task");
    }

    [Fact]
    public void Pulled_task_that_is_unknown_is_reported()
    {
        var f = new PlanFixture();
        f.Pulled.Add("15.99");
        Check.Has(f.Validate(), "pull.unknown-task", "15.99");
    }

    [Fact]
    public void Pulled_task_listed_twice_is_reported()
    {
        var f = new PlanFixture();
        f.PullForward("15.1");
        f.Pulled.Add("15.1");
        Check.Has(f.Validate(), "pull.duplicate", "15.1 more than once");
    }

    [Fact]
    public void Pulled_task_before_the_m07_gate_is_reported()
    {
        var f = new PlanFixture();
        f.PullForward("15.1");
        f.Order.Remove("15.1");
        f.Order.Insert(f.Order.IndexOf("8.10"), "15.1");
        Check.Has(f.Validate(), "pull.before-m07-gate", "must be in a wave after the M07 gate 8.10");
    }

    [Fact]
    public void Pulled_task_not_before_the_consumer_task_is_reported()
    {
        var f = new PlanFixture();
        f.PullForward("15.1");
        f.Order.Remove("15.1");
        f.Order.Insert(f.Order.IndexOf("10.3") + 1, "15.1");
        Check.Has(f.Validate(), "pull.not-before-flow", "must be in a wave before 10.3");
    }

    [Fact]
    public void Pulled_task_missing_from_a_consumer_after_list_is_reported()
    {
        var f = new PlanFixture();
        f.PullForward("15.1");
        f["13.13"].After.Remove("15.1");
        Check.Only(f.Validate(), "pull.missing-link", "Pulled-forward task 15.1 must be listed in 'after' of 13.13");
    }

    [Fact]
    public void Pulled_task_with_an_unpulled_m14_prerequisite_is_reported()
    {
        var f = new PlanFixture();
        f["15.2"].After.Add("15.1");
        f.PullForward("15.1");
        f.Pulled.Add("15.2");
        f.Order.Remove("15.2");
        f.Order.Insert(f.Order.IndexOf("10.3"), "15.2");
        foreach (var consumer in new[] { "10.3", "10.9", "13.13" })
        {
            f[consumer].After.Add("15.2");
        }

        f.Pulled.Remove("15.1");
        Check.Has(f.Validate(), "pull.closure", "Pulled-forward task 15.2 depends on M14 task 15.1, which is not pulled forward");
    }

    [Fact]
    public void Dependency_path_from_the_m14_gate_to_the_consumer_task_is_reported()
    {
        var f = new PlanFixture();
        f["10.3"].After.Add("15.14");
        Check.Has(f.Validate(), "pull.m14-gate-path", "A dependency path leads from the M14 gate 15.14 to 10.3");
    }

    // ------------------------------------------------------------------ decisions

    [Fact]
    public void Decision_used_before_it_is_decided_is_reported()
    {
        var f = new PlanFixture();
        f["2.5"].Decides.Add("OD-Y");
        f["2.4"].Uses.Add("OD-Y");
        Check.Only(f.Validate(), "decisions.order", "Task 2.4 (wave");
    }

    [Fact]
    public void Decision_used_in_the_same_wave_as_it_is_decided_is_reported()
    {
        var f = new PlanFixture();
        f["2.4"].Decides.Add("OD-Y");
        f["2.4"].Uses.Add("OD-Y");
        Check.Only(f.Validate(), "decisions.order", "uses decision OD-Y but must be in a wave strictly after 2.4");
    }

    [Fact]
    public void Decision_that_nobody_decides_is_reported()
    {
        var f = new PlanFixture();
        f["2.4"].Uses.Add("OD-Z");
        Check.Only(f.Validate(), "decisions.undecided", "Task 2.4 uses decision OD-Z, but no task lists it in 'decides'");
    }

    // ------------------------------------------------------------------ property coverage

    [Fact]
    public void Property_without_a_property_test_task_is_reported()
    {
        var f = new PlanFixture();
        f["6.1"].Body.Clear();
        Check.Has(f.Validate(), "property.uncovered", "Property 4 is not the subject of any property-test task");
    }

    [Fact]
    public void Property_outside_the_expected_range_is_reported()
    {
        var f = new PlanFixture();
        f["6.2"].Body.Add("    - **Property 9: Unknown**");
        Check.Has(f.Validate(), "property.unknown", "test Property 9, which is outside 1 to 4");
    }

    [Fact]
    public void Notes_list_that_differs_from_the_task_tags_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "4 (6.1)", "4 (6.2)"));
        Check.Only(findings, "property.notes-mismatch", "Property 4: the Notes list tasks {6.2} but the tasks carrying '**Property 4:**' are {6.1}");
    }

    [Fact]
    public void Rerun_map_that_differs_from_the_task_tags_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "Property 2 (2.3, 4.2)", "Property 2 (2.3, 4.3)"));
        Check.Has(findings, "property.rerun-mismatch", "Property 2: the re-run map lists {2.3, 4.3}");
    }

    [Fact]
    public void Missing_rerun_map_is_reported()
    {
        var findings = ValidateTasks(new PlanFixture(), t => Check.ReplaceFirst(t, "The re-run map is:", "The map is:"));
        Check.Has(findings, "property.map-missing", "re-run map");
    }

    [Fact]
    public void Rerun_before_its_contract_level_task_is_reported()
    {
        var f = new PlanFixture();
        f["4.2"].After.Clear();
        f["4.2"].After.Add("1.1");
        f.Order.Remove("4.2");
        f.Order.Insert(f.Order.IndexOf("2.3"), "4.2");
        Check.Has(f.Validate(), "property.rerun-order", "re-run 4.2");
    }

    [Fact]
    public void Rerun_without_a_prerequisite_naming_the_capability_is_reported()
    {
        var f = new PlanFixture();
        f["4.2"].After.Clear();
        Check.Only(f.Validate(), "property.rerun-no-capability", "Re-run task 4.2 of Property 2 has no prerequisite");
    }

    [Fact]
    public void Rerun_after_the_gate_that_requires_it_is_reported()
    {
        var f = new PlanFixture();
        f.Order.Remove("4.2");
        f.Order.Insert(f.Order.IndexOf("4.24") + 1, "4.2");
        var findings = f.Validate();
        Check.Has(findings, "property.rerun-after-required-gate", "re-run 4.2");
        Check.Has(findings, "property.rerun-after-gate", "before the M03 gate 4.24");
    }
}
