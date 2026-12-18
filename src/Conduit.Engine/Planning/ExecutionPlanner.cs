using Conduit.Core.Workflows;

namespace Conduit.Engine.Planning;

/// <summary>
/// Orders a workflow's steps for execution and reports cycles.
/// </summary>
public sealed class ExecutionPlanner
{
    /// <summary>
    /// Assigns each step a stage using Kahn's algorithm, levelled so that a step's stage
    /// is one past the deepest of its predecessors. Steps left unassigned when the queue
    /// drains are, by definition, the ones inside a cycle.
    /// </summary>
    public ExecutionPlan Plan(WorkflowDefinition workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);

        // First definition wins on a duplicate id rather than throwing. Planning has to
        // be total over any definition it is handed: a duplicate is a real defect, but
        // it is the validator's job to report it as CND001 against the offending step,
        // and it cannot do that if building the plan throws first.
        var steps = new Dictionary<string, WorkflowStep>(StringComparer.Ordinal);
        foreach (var step in workflow.Steps)
        {
            steps.TryAdd(step.Id, step);
        }

        // Only edges whose endpoints both exist contribute to ordering. Dangling edges
        // are reported by the validator; ignoring them here keeps planning total.
        var edges = workflow.Edges
            .Where(e => steps.ContainsKey(e.FromStepId) && steps.ContainsKey(e.ToStepId))
            .ToList();

        var successors = steps.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var predecessors = steps.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var indegree = steps.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);

        foreach (var e in edges)
        {
            // A duplicated edge must not inflate the indegree, or the target never
            // reaches zero and is misreported as cyclic.
            if (successors[e.FromStepId].Contains(e.ToStepId))
            {
                continue;
            }

            successors[e.FromStepId].Add(e.ToStepId);
            predecessors[e.ToStepId].Add(e.FromStepId);
            indegree[e.ToStepId]++;
        }

        var stage = steps.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var ready = new Queue<string>(indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key));
        var settled = new List<string>();

        while (ready.Count > 0)
        {
            var current = ready.Dequeue();
            settled.Add(current);

            foreach (var next in successors[current])
            {
                stage[next] = Math.Max(stage[next], stage[current] + 1);
                if (--indegree[next] == 0)
                {
                    ready.Enqueue(next);
                }
            }
        }

        var cyclic = steps.Keys.Except(settled, StringComparer.Ordinal).ToList();

        var ancestors = ComputeAncestors(settled, predecessors);

        var planned = settled
            .Select(id => new PlannedStep
            {
                Step = steps[id],
                Stage = stage[id],
                Incoming = edges.Where(e => e.ToStepId == id).ToList(),
                Ancestors = ancestors[id]
            })
            .OrderBy(p => p.Stage)
            .ThenBy(p => p.Step.Id, StringComparer.Ordinal)
            .ToList();

        return new ExecutionPlan { Steps = planned, CyclicStepIds = cyclic };
    }

    /// <summary>
    /// Transitive closure of the predecessor relation. Walking in settled (topological)
    /// order means every predecessor's own ancestor set is already complete, so one pass
    /// is enough.
    /// </summary>
    private static Dictionary<string, IReadOnlySet<string>> ComputeAncestors(
        IReadOnlyList<string> topologicalOrder,
        IReadOnlyDictionary<string, List<string>> predecessors)
    {
        var result = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);

        foreach (var id in topologicalOrder)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in predecessors[id])
            {
                set.Add(p);
                if (result.TryGetValue(p, out var inherited))
                {
                    set.UnionWith(inherited);
                }
            }
            result[id] = set;
        }

        return result;
    }
}
