using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

#if !NET48
using System.Runtime.Loader;
#endif
using System.Windows.Forms;

namespace SenDev.XafSame;

static class Program
{
    private const string DevExpressExpressAppWinPattern = "DevExpress.ExpressApp.Win.v{0}";
    private const string DevExpressExpressAppPattern = "DevExpress.ExpressApp.v{0}";
    private const string DesignTimeApplicationFactoryInterfaceName = "DevExpress.ExpressApp.Design.IDesignTimeApplicationFactory";
    private const string disclaimerAcknowledgedFileName = "disclaimer_acknowledged.txt";

    private static readonly List<string> referenceFiles = new List<string>();
    private static string? devExpressVersion;
    private static AssemblyHelper? assemblyHelper;
    private static ILogger? logger;
    private static readonly string applicationDataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "SenDevGmbH", "XafSame");

    private static readonly string disclaimerAcknowledgedFile = Path.Combine(applicationDataDirectory, disclaimerAcknowledgedFileName);

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {

#if !NET48
        ApplicationConfiguration.Initialize();
#endif
        if (!IsDisclaimerAcknowledged())
        {
            ShowDisclaimerDialog();
        }

        if (args.Length == 0)
        {
            MessageBox.Show("Please provide the model differences file as an argument.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string modelDifferencesFileName = args[0];
        if (!File.Exists(modelDifferencesFileName))
        {
            MessageBox.Show($"Model differences file '{args[0]}' does not exist.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Form? modelEditorForm = null;

        var splashFrom = new SplashForm(() =>
        {

            modelEditorForm = CreateModelEditorForm(modelDifferencesFileName);
        });


        logger = splashFrom.Logger;

        if (splashFrom.ShowDialog() != DialogResult.OK)
        {
            return;
        }
        Application.Run(modelEditorForm!);
    }


    private static bool IsDisclaimerAcknowledged()
    {
        return File.Exists(disclaimerAcknowledgedFile);
    }

    private static void ShowDisclaimerDialog()
    {
        using (var disclaimerForm = new DisclaimerForm())
        {
            if (disclaimerForm.ShowDialog() == DialogResult.OK)
            {
                if (!Directory.Exists(applicationDataDirectory))
                {
                    Directory.CreateDirectory(applicationDataDirectory);
                }
                File.WriteAllText(disclaimerAcknowledgedFile, "Acknowledged");
            }
            else
            {
                Environment.Exit(0);
            }
        }
    }


    private static Form CreateModelEditorForm(string modelDifferencesFileName)
    {
        var projectPath = FindProjectFile(modelDifferencesFileName);
        if (string.IsNullOrWhiteSpace(projectPath))
            throw new InvalidOperationException("Project file not found.");


        logger!.LogInfo($"Project file found: {projectPath}");

        var referenceAssembliesCollector = new ReferenceAssembliesCollector(projectPath, logger);
        

        referenceFiles.AddRange(referenceAssembliesCollector.GetReferencedAssemblies(out var outputDllPath));

        if (string.IsNullOrWhiteSpace(outputDllPath))
            throw new InvalidOperationException("Output dll path cannot be determined from project file.");

        DateTime latestDllTime = DateTime.MinValue;

        assemblyHelper = new AssemblyHelper(outputDllPath, referenceFiles);
#if NET48
        IAssemblyLoader assemblyLoader = null!;
#else
        IAssemblyLoader assemblyLoader = new NetCoreAssemblyLoader(assemblyHelper);
#endif  
        devExpressVersion = GetDevExpressVersion(assemblyLoader, outputDllPath);

        if (devExpressVersion == null)
            throw new InvalidOperationException("Cannot determine DevExpress version");

        logger!.LogInfo($"DevExpress version: {devExpressVersion}");

        AddWindowsAssembliesLocations();

        assemblyLoader.InitializeAssemblyResolution();
        logger.LogInfo("Creating instance of WinApplication...");
        assemblyLoader.CreateInstance(DevExpressExpressAppWinAssemblyName, "DevExpress.ExpressApp.Win.WinApplication");

        EnableDesignMode(assemblyLoader);

        var controller = LoadModel(assemblyLoader, outputDllPath, modelDifferencesFileName);
        object settings = CreateObject<object>(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.Utils.NullSettingsStorage");
        Form form = CreateObject<Form>(assemblyLoader, DevExpressExpressAppWinAssemblyName, "DevExpress.ExpressApp.Win.Core.ModelEditor.ModelEditorForm",
            controller, settings);
        return form;
    }

    private static void EnableDesignMode(IAssemblyLoader assemblyLoader)
    {
        //The Model Editor ImagePicker disables all tabs except the one for the current platform
        //(PNG/Fluent/Blazor for a WinForms app) unless ImageLoader runs in design mode.
        var imageLoaderType = GetType(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.Utils.ImageLoader");
        var imageLoaderInstance = GetStaticPropertyValue(imageLoaderType, "Instance");
        imageLoaderType.GetProperty("IsDesignMode")?.SetValue(imageLoaderInstance, true);
    }

    private static void AddWindowsAssembliesLocations()
    {
        AddWindowsAssemblyLocation($"DevExpress.ExpressApp.Win.v{devExpressVersion}.dll", "devexpress.expressapp.win");
        AddWindowsAssemblyLocation($"DevExpress.XtraBars.v{devExpressVersion}.dll", "devexpress.win.navigation");
        AddWindowsAssemblyLocation($"DevExpress.XtraEditors.v{devExpressVersion}.dll", "devexpress.win.navigation");
        AddWindowsAssemblyLocation($"DevExpress.Utils.v{devExpressVersion}.dll", "devexpress.utils");
        AddWindowsAssemblyLocation($"DevExpress.Data.Desktop.v{devExpressVersion}.dll", "devexpress.data.desktop");
        AddWindowsAssemblyLocation($"DevExpress.XtraTreeList.v{devExpressVersion}.dll", "devexpress.win.treelist");
        AddWindowsAssemblyLocation($"DevExpress.XtraRichEdit.v{devExpressVersion}.dll", "devexpress.win.richedit");
        AddWindowsAssemblyLocation($"DevExpress.XtraVerticalGrid.v{devExpressVersion}.dll", "devexpress.win.verticalgrid");
        AddWindowsAssemblyLocation($"DevExpress.XtraLayout.v{devExpressVersion}.dll", "devexpress.win.navigation");
        AddWindowsAssemblyLocation($"DevExpress.XtraNavBar.v{devExpressVersion}.dll", "devexpress.win");
        AddWindowsAssemblyLocation($"DevExpress.XtraGrid.v{devExpressVersion}.dll", "devexpress.win.grid");
        AddWindowsAssemblyLocation($"DevExpress.DataAccess.v{devExpressVersion}.UI.dll", "devexpress.dataaccess.ui");
    }

    private static void AddWindowsAssemblyLocation(string dllName, string packageName)
    {
        var expressAppWinLocation = ReferenceAssembliesCollector.GuessLocationOfDevExpressWinAssembly(referenceFiles, devExpressVersion!, dllName, packageName);
        if (expressAppWinLocation != null)
        {
            referenceFiles.Add(expressAppWinLocation);
            assemblyHelper!.AddAssemblyPath(expressAppWinLocation);
        }
    }





    public static string DevExpressExpressAppWinAssemblyName =>
        string.Format(CultureInfo.InvariantCulture, DevExpressExpressAppWinPattern, devExpressVersion);

    public static string DevExpressExpressAppAssemblyName =>
        string.Format(CultureInfo.InvariantCulture, DevExpressExpressAppPattern, devExpressVersion);

    private static string? GetDevExpressVersion(IAssemblyLoader assemblyLoader, string assemblyPath)
    {
        var regex = new Regex(@"DevExpress.*v(?<version>\d\d.\d)");
        var assembly = ReflectionOnlyLoadFrom(assemblyLoader, assemblyPath);
        var referencedAssemblies = assembly.GetReferencedAssemblies();
        foreach (var referencedAssembly in referencedAssemblies)
        {
            if (!string.IsNullOrWhiteSpace(referencedAssembly.Name))
            {
                var match = regex.Match(referencedAssembly.Name);
                if (match.Success)
                {
                    return match.Groups["version"].Value;
                }
            }
        }

        return null;
    }

    private static Assembly ReflectionOnlyLoadFrom(IAssemblyLoader assemblyLoader, string assemblyPath)
    {

        return assemblyLoader.ReflectionOnlyLoadFrom(assemblyPath);
        //#if NET48
        //        return Assembly.ReflectionOnlyLoadFrom(assemblyPath);
        //#else
        //        return Assembly.LoadFrom(assemblyPath);
        //#endif
    }

    private static T CreateObject<T>(IAssemblyLoader assemblyLoader, string assemblyName, string typeName, params object?[] args) where T : class
    {
        var type = GetType(assemblyLoader, assemblyName, typeName);
        var obj = (T?)assemblyLoader.CreateInstance(type, args);

        if (obj == null)
            throw new InvalidOperationException($"Cannot create instance of {typeName}");

        return obj;
    }

    private static Type GetType(IAssemblyLoader assemblyLoader, string assemblyName, string typeName)
    {
        var assembly = assemblyLoader.LoadAssemblyByName(assemblyName);
        var type = assembly.GetType(typeName);
        if (type == null)
            throw new InvalidOperationException($"Type {typeName} not found in assembly {assemblyName}");

        return type;
    }


    private static Assembly? FindAssembly(AssemblyName assemblyName)
    {
        var assemblyFileName = referenceFiles.FirstOrDefault(rf => string.Equals(Path.GetFileNameWithoutExtension(rf), assemblyName.Name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetExtension(rf), ".dll", StringComparison.OrdinalIgnoreCase));
        if (assemblyFileName == null)
            return null;

        return Assembly.LoadFrom(assemblyFileName);
    }

    private static string? FindProjectFile(string modelFilePath)
    {
        var directory = Path.GetDirectoryName(modelFilePath);
        if (directory == null) return null;

        var files = Directory.GetFiles(directory, "*.csproj", SearchOption.TopDirectoryOnly);
        return files.FirstOrDefault();
    }

    private static object LoadModel(IAssemblyLoader assemblyLoader, string moduleDllPath, string modelPath)
    {
        Assembly assembly = LoadAssembly(assemblyLoader, moduleDllPath);
        var moduleType = assembly.GetTypes().FirstOrDefault(t => t.BaseType?.Name == "ModuleBase");
        if (moduleType == null)
            throw new InvalidOperationException("Module not found.");

        //Applications configured with the application builder (Blazor, Web API, .NET WinForms) register their modules in Startup
        //instead of ModuleBase.RequiredModuleTypes. The complete module list is only available from the application instance.
        var applicationFactoryType = assembly.GetTypes().FirstOrDefault(t => !t.IsAbstract && !t.IsInterface
            && t.GetInterfaces().Any(i => i.FullName == DesignTimeApplicationFactoryInterfaceName));

        //Loading DevExpress.ExpressApp.Xpo assembly, since AssemblyHelper.TryGetType searches already loaded assemblies in the current AppDomain.
        //If the assembly is not loaded, module not find exported types automatically.
        try
        {
            assemblyLoader.LoadAssemblyByName($"DevExpress.ExpressApp.Xpo.v{devExpressVersion}");
        }
        catch
        {

        }

        dynamic designerModuleFactory = CreateObject<object>(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.Utils.DesignerModelFactory");

        //Model.DesignedDiffs.xafml belongs to the module itself and is edited without the application.
        bool isModuleModel = Path.GetFileName(modelPath).StartsWith("Model.DesignedDiffs", StringComparison.OrdinalIgnoreCase);
        dynamic? application = applicationFactoryType == null || isModuleModel ? null : CreateDesignTimeApplication(applicationFactoryType, modelPath);
        dynamic module = FindApplicationModule((object?)application, moduleType) ??Activator.CreateInstance(moduleType) ?? throw new InvalidOperationException("Module is null");
        object? typesInfo = application?.TypesInfo ??GetStaticPropertyValue(GetType(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.XafTypesInfo"), "Instance");
        Type initializerType = GetType(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.Design.DefaultTypesInfoInitializer");

        Func<Type, IEnumerable<Type>> findTypesFunc = baseType => assembly.GetTypes().Where(baseType.IsAssignableFrom);
        Func<string, string, object?> findEntityContextTypesFunc = (assemblyName, typeName) =>
                         InvokeStaticMethod(initializerType, "CreateTypesInfoInitializer", Path.GetDirectoryName(moduleDllPath),
                             assemblyName, typeName);

        logger!.LogInfo("Initializing types info...");
        InvokeStaticMethod(initializerType, "Initialize",
            typesInfo,
            findTypesFunc,
            findEntityContextTypesFunc, null);

        logger.LogInfo("Creating modules manager...");
        var modulesManager = application == null
            ? designerModuleFactory.CreateModulesManager(module, Path.GetDirectoryName(moduleDllPath))
            : designerModuleFactory.CreateModulesManager(application, (string?)null, Path.GetDirectoryName(moduleDllPath));

        dynamic fileModelStore = CreateObject<object>(assemblyLoader, DevExpressExpressAppAssemblyName, "DevExpress.ExpressApp.FileModelStore",
            Path.GetDirectoryName(modelPath), Path.GetFileNameWithoutExtension(modelPath));
        if (application == null)
            module.DiffsStore = fileModelStore;

        logger.LogInfo("Creating application model...");
        var applicationModel = application == null
            ? designerModuleFactory.CreateApplicationModel(module, modulesManager, fileModelStore)
            : designerModuleFactory.CreateApplicationModel(application, modulesManager, (string?)null, fileModelStore);

        logger.LogInfo("Initializing ModelEditorViewController...");
        dynamic modelEditorViewController = CreateObject<object>(assemblyLoader, DevExpressExpressAppWinAssemblyName,
            "DevExpress.ExpressApp.Win.Core.ModelEditor.ModelEditorViewController", applicationModel, fileModelStore);
        var moduleDiffStoreInfoType = GetType(assemblyLoader, DevExpressExpressAppWinAssemblyName, "DevExpress.ExpressApp.Win.Core.ModelEditor.ModuleDiffStoreInfo");
        var moduleDiffStoreInfo = Activator.CreateInstance(moduleDiffStoreInfoType, moduleType, fileModelStore, module.Name);
        var storesListType = typeof(List<>).MakeGenericType(moduleDiffStoreInfoType);

        dynamic? storesList = Activator.CreateInstance(storesListType);
        if (storesList == null)
            throw new InvalidOperationException("Cannot create instance of List<modueDiffStoreInfoType>");

        storesList.Add(moduleDiffStoreInfo);
        modelEditorViewController.SetModuleDiffStore(storesList);

        return modelEditorViewController;

    }


    private static object CreateDesignTimeApplication(Type applicationFactoryType, string modelPath)
    {
        logger!.LogInfo($"Creating application using {applicationFactoryType.FullName}...");

        //The host builder looks for appsettings.json in the current directory.
        var projectDirectory = Path.GetDirectoryName(Path.GetFullPath(modelPath));
        if (!string.IsNullOrEmpty(projectDirectory))
            Environment.CurrentDirectory = projectDirectory;

        var factory = Activator.CreateInstance(applicationFactoryType) ?? throw new InvalidOperationException("Application factory is null");
        var createMethod = applicationFactoryType.GetInterfaces().First(i => i.FullName == DesignTimeApplicationFactoryInterfaceName).GetMethod("Create")
            ?? throw new InvalidOperationException("IDesignTimeApplicationFactory.Create method not found.");
        return createMethod.Invoke(factory, null) ?? throw new InvalidOperationException("Application is null");
    }

    private static object? FindApplicationModule(object? application, Type moduleType)
    {
        if (application == null)
            return null;

        foreach (var module in ((dynamic)application).Modules)
        {
            if (module.GetType() == moduleType)
                return module;
        }
        return null;
    }

    private static object? GetStaticPropertyValue(Type type, string propertyName)
    {
        var property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static);
        if (property == null)
            throw new ArgumentException($"Property {propertyName} not found", nameof(propertyName));

        return property.GetValue(null);
    }

    private static object? InvokeStaticMethod(Type type, string methodName, params object?[] args)
    {
        var method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
        if (method == null)
            throw new ArgumentException($"Method {methodName} not found", nameof(methodName));

        return method.Invoke(null, args);

    }

    private static string GetAssemblyFileName(string directory, string? assemblyName)
    {
        return Path.Combine(directory, assemblyName + ".dll");
    }



    private static Assembly LoadAssembly(IAssemblyLoader assemblyLoader, string assemblyPath)
    {
        return assemblyLoader.LoadAssemblyByPath(assemblyPath);
    }

#if !NET48


#else
    private static Assembly LoadAssembly(string moduleDllPath)
    {
        InitializeAssemblyResolution();
        return Assembly.LoadFile(moduleDllPath);
    }

    private static void InitializeAssemblyResolution()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            AssemblyName assemblyName = new AssemblyName(e.Name);
            return FindAssembly(assemblyName);
        };
    }

#endif
}
