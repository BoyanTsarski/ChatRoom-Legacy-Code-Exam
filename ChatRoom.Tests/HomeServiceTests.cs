using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.Home;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class HomeServiceTests : UnitTestsBase
    {
        private IHomeService homeService;

        [SetUp]
        public void SetUp()
        {
            this.homeService = new HomeService(this.dbContext);
        }

        [Test]
        public async Task Test_GetUserRooms_ReturnsCorrectChatRooms()
        {
            // Act
            HomeViewModel model = await this.homeService.GetUserRoomsAsync(this.testDb.GuestUser.Id);

            // Assert
            Assert.That(model.ChatRooms, Has.Count.EqualTo(2));
            Assert.Multiple(() =>
            {
                Assert.That(model.ChatRooms.Select(r => r.Id),
                    Is.EqualTo(new[] { this.testDb.LondonChatRoom.Id, this.testDb.UniChatRoom.Id }));
                Assert.That(model.ChatRooms.Select(r => r.Name),
                    Is.EqualTo(new[] { this.testDb.LondonChatRoom.Name, this.testDb.UniChatRoom.Name }));
                Assert.That(model.ChatRooms.Select(r => r.Owner),
                    Is.EqualTo(new[] { this.testDb.GuestUser.UserName, this.testDb.GuestUserTwo.UserName }));
            });
        }

        [Test]
        public async Task Test_GetUserRooms_ReturnsOnlyRoomsTheUserIsMemberOf()
        {
            // Maria is not a member of any room yet
            HomeViewModel before = await this.homeService.GetUserRoomsAsync(this.testDb.UserMaria.Id);

            this.dbContext.ChatRoomsUsers.Add(new ChatRoomUser
            {
                ChatRoomId = this.testDb.UniChatRoom.Id,
                ChatUserId = this.testDb.UserMaria.Id,
            });
            await this.dbContext.SaveChangesAsync();

            HomeViewModel after = await this.homeService.GetUserRoomsAsync(this.testDb.UserMaria.Id);

            Assert.Multiple(() =>
            {
                Assert.That(before.ChatRooms, Is.Empty);
                Assert.That(after.ChatRooms.Select(r => r.Id), Is.EqualTo(new[] { this.testDb.UniChatRoom.Id }));
            });
        }
    }
}
