
using System.Threading;
using System.Threading.Tasks;

namespace DroneMissionManager.Services
{
    public interface IAssistantService
    {
        Task<string> GetAnswerAsync(
            string question,
            string systemContext,
            CancellationToken cancellationToken = default);
    }
}
