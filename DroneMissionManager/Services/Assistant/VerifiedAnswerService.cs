namespace DroneMissionManager.Services.Assistant;

public sealed class VerifiedAnswerService
{
    private readonly List<IQuestionAnswerer> answerers = new()
    {
        new DroneCountAnswerer(), new IncompleteMissionAnswerer(), new MissionByStatusAnswerer(), new MissionSummaryAnswerer(),
        new LatestMissionAnswerer(), new FlightDurationAnswerer(), new RecentFlightsAnswerer(),
        new FlightCountAnswerer(), new WarningLogAnswerer(), new LogCountAnswerer(),
        new MaintenanceNeedAnswerer(), new ReadinessAnswerer(), new PilotHoursAnswerer()
    };

    public bool TryAnswer(string text, DataSnapshot data, out string answer)
    {
        Question question = new(text);
        IQuestionAnswerer? match = answerers.FirstOrDefault(a => a.CanAnswer(question));
        answer = match?.Answer(question, data) ?? "";
        return match != null;
    }
}
