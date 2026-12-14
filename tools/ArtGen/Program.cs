using SandBox.Core.Art;

namespace ArtGen;

// base ブロックの絵（BaseBlockArt）を mods/base/textures/ へ書き出す道具。
// 絵の中身は Core の BaseBlockArt が決める。ここは書き出すだけ。
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("使い方: dotnet run --project tools/ArtGen -- <リポジトリのルート>");
            return 2;
        }

        return Run(args[0]);
    }

    // root の下の mods/base/textures/ へ、BaseBlockArt.Names の各絵を書く。
    // 1 つでも保存に失敗したら、理由を標準エラーへ出して 1 を返す。
    public static int Run(string root)
    {
        string textures = Path.Combine(root, ArtNames.TextureDirectory.Replace('/', Path.DirectorySeparatorChar));
        var store = new ArtFileStore(root);
        int failures = 0;
        foreach (string name in BaseBlockArt.Names)
        {
            ArtSaveResult result = store.Save(name, BaseBlockArt.Create(name));
            if (!result.Ok)
            {
                failures++;
                Console.Error.WriteLine($"保存に失敗しました: {name}（{result.Error}）");
            }
        }

        if (failures > 0)
        {
            return 1;
        }

        Console.WriteLine($"書き出しました: {textures}（{BaseBlockArt.Names.Length} 枚）");
        return 0;
    }
}
