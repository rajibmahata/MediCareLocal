using MediCareLocal.Application.Auth;
using MediCareLocal.Application.Notifications;
using MediCareLocal.Application.Privacy;

namespace MediCareLocal.UnitTests.Notifications;

/// <summary>Finds a planner that reads a patient and forgot to ask for the consent whatsapp_messages.</summary>
public sealed class PatientPlannerTests
{
    private static readonly List<Type> Planners =
        [.. typeof(INotificationPlanner).Assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(INotificationPlanner)))];

    [Fact]
    public void EveryPlannerThatReadsAPatient_AsksPhoneChannel()
    {
        var forPatients = Planners.Where(planner => Needs(planner).Contains(typeof(IPatientRepository))).ToList();

        Assert.NotEmpty(forPatients);
        Assert.All(forPatients, planner => Assert.Contains(typeof(PhoneChannel), Needs(planner)));
    }

    // What the constructor takes, also through our own classes such as BookingMessages.
    private static HashSet<Type> Needs(Type type)
    {
        var needs = new HashSet<Type>();
        var open = new Queue<Type>([type]);
        while (open.TryDequeue(out var next))
        {
            foreach (var need in next.GetConstructors().SelectMany(one => one.GetParameters()).Select(one => one.ParameterType))
            {
                if (needs.Add(need) && need.IsClass && need.Assembly == type.Assembly)
                {
                    open.Enqueue(need);
                }
            }
        }

        return needs;
    }
}
