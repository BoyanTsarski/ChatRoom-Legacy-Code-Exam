using System.Threading.Tasks;

namespace ChatRoom.Services.Contracts
{
    public interface IMessageService
    {
        Task<int> SaveMessageAsync(int chatRoomId, string content, string ownerId);
    }
}
