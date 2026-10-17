using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HybridFS.FileProvider;
using HybridFS.FileSystem;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HybridFS.XUnitTest
{
    public class FileProviderUnitTest
    {
        private IFileManager GetFileManager()
        {
            ServiceCollection services = new ServiceCollection();

            services.AddHybridFS_Sqlite();

            var serviceProvider = services.BuildServiceProvider();

            var manager = serviceProvider.GetService<IFileManager>();

            return manager;
        }

        [Fact]
        public void HybridFS_GetFileAndCheckInformation()
        {
            var manager = GetFileManager();
            var fileProvider = new HybridFSFileProvider(manager);

            // 自包含：随机文件名避免共享库重复冲突（原断言依赖作者 2020 年本机的存量数据，已不可复现）
            // FileProvider 契约使用 '/' 分隔的虚拟路径（'\' 为非法字符）
            var fileName = Path.GetRandomFileName();
            var content = Encoding.UTF8.GetBytes("file-provider-test-content");
            string filePath = @"/FileProviderTest/" + fileName;
            using (var stream = new MemoryStream(content))
            {
                manager.CreateFileFromStreamAsync(filePath, stream).Wait();
            }

            var fileInfo = fileProvider.GetFileInfo(filePath);

            Assert.True(fileInfo.Exists);
            Assert.False(fileInfo.IsDirectory);
            Assert.Equal(fileName, fileInfo.Name);
            Assert.Equal(content.Length, fileInfo.Length);
        }

        [Fact]
        public void HybridFS_GetRootContents()
        {
            var manager = GetFileManager();
            var fileProvider = new HybridFSFileProvider(manager);

            // 根目录为隐含目录（库中无实体条目），对子目录的内容做断言
            var fileName = Path.GetRandomFileName();
            string filePath = @"/FileProviderTest/" + fileName;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("root-content")))
            {
                manager.CreateFileFromStreamAsync(filePath, stream).Wait();
            }

            var folderInfo = fileProvider.GetDirectoryContents("/FileProviderTest");

            Assert.True(folderInfo.Exists);
            Assert.Contains(folderInfo, x => x.Name == fileName);
        }
    }
}
