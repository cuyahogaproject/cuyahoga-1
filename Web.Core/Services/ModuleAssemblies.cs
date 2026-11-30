using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using Microsoft.AspNetCore.Mvc.ApplicationParts;

namespace Cuyahoga.Web.Core.Services
{
	/// <summary>
	/// The modules of the site, loaded at startup from their folders: the site doesn't reference any module, so a module
	/// is added by copying its folder into Modules and restarting the site.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The assemblies are in Modules/{module}/bin, the ones of the built-in modules in Install/Modules/bin (next to their
	/// install scripts), with the satellite assemblies of their texts in {culture}/ subfolders. A bin folder can also
	/// have the assemblies that a module needs and the site doesn't have.
	/// </para>
	/// <para>
	/// All of them are loaded into the default load context when they're asked for by name (Resolving), so the
	/// assembly-qualified names in the database (cuyahoga_moduletype, module settings), the NHibernate mappings and
	/// Windsor find them, and they share the types of the site. An assembly that references Cuyahoga.Web.Core is a
	/// module: it's loaded at startup and added to MVC as an application part, so the site finds its view components,
	/// controllers, admin pages and compiled views. Assemblies that the site already has always come from the site.
	/// </para>
	/// </remarks>
	public sealed class ModuleAssemblies
	{
		private static readonly string SiteAssemblyName = typeof(ModuleAssemblies).Assembly.GetName().Name;

		private readonly IReadOnlyList<string> _binDirectories;
		private readonly Dictionary<string, string> _pathsByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		private readonly List<Assembly> _modules = new List<Assembly>();
		private readonly List<string> _problems = new List<string>();

		private ModuleAssemblies(IReadOnlyList<string> binDirectories)
		{
			this._binDirectories = binDirectories;
		}

		/// <summary>
		/// The module assemblies.
		/// </summary>
		public IReadOnlyList<Assembly> Modules => this._modules;

		/// <summary>
		/// What went wrong while loading, for the log: the site starts without the modules that failed.
		/// </summary>
		public IReadOnlyList<string> Problems => this._problems;

		/// <summary>
		/// Finds and loads the modules of the site in the folder of the site (the content root).
		/// </summary>
		public static ModuleAssemblies Load(string siteDirectory)
		{
			var binDirectories = new List<string> { Path.Combine(siteDirectory, "Install", "Modules", "bin") };
			string modulesDirectory = Path.Combine(siteDirectory, "Modules");
			if (Directory.Exists(modulesDirectory))
			{
				binDirectories.AddRange(Directory.GetDirectories(modulesDirectory)
					.OrderBy(directory => directory, StringComparer.OrdinalIgnoreCase)
					.Select(directory => Path.Combine(directory, "bin")));
			}
			var assemblies = new ModuleAssemblies(binDirectories.Where(Directory.Exists).ToList());
			assemblies.IndexAssemblies();
			AssemblyLoadContext.Default.Resolving += assemblies.Resolve;
			assemblies.LoadModules();
			return assemblies;
		}

		/// <summary>
		/// Adds the modules to MVC: their view components, controllers, Razor Pages and compiled views.
		/// </summary>
		public void AddApplicationParts(ApplicationPartManager partManager)
		{
			foreach (Assembly module in this._modules)
			{
				foreach (ApplicationPart part in ApplicationPartFactory.GetApplicationPartFactory(module).GetApplicationParts(module))
				{
					partManager.ApplicationParts.Add(part);
				}
			}
		}

		private void IndexAssemblies()
		{
			foreach (string binDirectory in this._binDirectories)
			{
				foreach (string path in Directory.GetFiles(binDirectory, "*.dll"))
				{
					string name = Path.GetFileNameWithoutExtension(path);
					if (this._pathsByName.TryGetValue(name, out string existing))
					{
						this._problems.Add($"{path} is ignored: {existing} has the same name.");
						continue;
					}
					this._pathsByName.Add(name, path);
				}
			}
		}

		private void LoadModules()
		{
			foreach (KeyValuePair<string, string> assembly in this._pathsByName.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
			{
				try
				{
					if (!ReferencesSite(assembly.Value))
					{
						continue;
					}
					Assembly module = AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName(assembly.Key));
					if (!String.Equals(module.Location, assembly.Value, StringComparison.OrdinalIgnoreCase))
					{
						this._problems.Add($"{assembly.Value} is ignored: the site has an assembly with the same name.");
						continue;
					}
					this._modules.Add(module);
				}
				catch (Exception ex)
				{
					this._problems.Add($"{assembly.Value} can't be loaded: {ex.Message}");
				}
			}
		}

		/// <summary>
		/// Does the assembly reference the site (the base classes of modules)? Read from the metadata, without loading
		/// the assembly.
		/// </summary>
		private static bool ReferencesSite(string path)
		{
			using FileStream stream = File.OpenRead(path);
			using var peReader = new PEReader(stream);
			if (!peReader.HasMetadata)
			{
				return false;
			}
			MetadataReader metadata = peReader.GetMetadataReader();
			if (!metadata.IsAssembly)
			{
				return false;
			}
			return metadata.AssemblyReferences
				.Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
				.Contains(SiteAssemblyName, StringComparer.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Loads an assembly of the bin folders that the default load context doesn't find: a module, an assembly that
		/// a module needs, or a satellite assembly ({culture}/{name}.resources.dll).
		/// </summary>
		private Assembly Resolve(AssemblyLoadContext context, AssemblyName name)
		{
			string path = null;
			if (!String.IsNullOrEmpty(name.CultureName))
			{
				path = this._binDirectories
					.Select(directory => Path.Combine(directory, name.CultureName, name.Name + ".dll"))
					.FirstOrDefault(File.Exists);
			}
			else
			{
				this._pathsByName.TryGetValue(name.Name, out path);
			}
			return path != null ? context.LoadFromAssemblyPath(path) : null;
		}
	}
}
