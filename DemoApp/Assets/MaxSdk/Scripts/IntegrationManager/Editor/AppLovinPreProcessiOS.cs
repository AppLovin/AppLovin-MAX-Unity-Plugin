//
//  AppLovinBuildPreProcessiOS.cs
//  AppLovin MAX Unity Plugin
//
//  Created by Jonathan Liu on 10/17/2023.
//  Copyright © 2023 AppLovin. All rights reserved.
//

#if UNITY_IOS

using System;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace AppLovinMax.Scripts.IntegrationManager.Editor
{
    public class AppLovinPreProcessiOS : AppLovinPreProcess, IPreprocessBuildWithReport
    {
        public void OnPreprocessBuild(BuildReport report)
        {
#if !UNITY_2021_3_OR_NEWER
            // The iOS SDK and adapters are Swift packages, and External Dependency Manager adds Swift packages to the
            // Xcode project only on Unity 2021.3 or newer. Without them the Xcode build fails with undefined AppLovin symbols.
            MaxSdkLogger.UserError("The AppLovin MAX iOS SDK and adapters are Swift packages, which require Unity 2021.3 or newer. Upgrade Unity, or the iOS build will fail to link AppLovinSDK.");
#endif
            AddGoogleCmpDependencyIfNeeded();
        }

        private const string ElementNameIosPods = "iosPods";
        private const string ElementNameIosPod = "iosPod";
        private const string ElementNameRemoteSwiftPackage = "remoteSwiftPackage";
        private const string ElementNameSwiftPackage = "swiftPackage";
        private const string AttributeNameName = "name";
        private const string AttributeNameUrl = "url";
        private const string AttributeNameVersion = "version";
        private const string AttributeNameUpToNextMajor = "upToNextMajor";
        private const string AttributeNameReplacesPod = "replacesPod";

        // Google UMP is added as a Swift package; the iOS SDK and adapters are no longer published as pods, so a project
        // with only AppLovin dependencies needs no CocoaPods. Version "3.1.0" up to next major matches the former pod
        // requirement "~> 3.1".
        private const string UmpDependencyPod = "GoogleUserMessagingPlatform";
        private const string UmpSwiftPackageUrl = "https://github.com/googleads/swift-package-manager-google-user-messaging-platform.git";
        private const string UmpSwiftPackageVersion = "3.1.0";
        private const string UmpSwiftPackageProduct = "GoogleUserMessagingPlatform";

        private static void AddGoogleCmpDependencyIfNeeded()
        {
            if (AppLovinInternalSettings.Instance.ConsentFlowEnabled)
            {
                var umpDependency = new XElement(ElementNameRemoteSwiftPackage,
                    new XAttribute(AttributeNameUrl, UmpSwiftPackageUrl),
                    new XAttribute(AttributeNameVersion, UmpSwiftPackageVersion),
                    new XAttribute(AttributeNameUpToNextMajor, "true"),
                    new XElement(ElementNameSwiftPackage,
                        new XAttribute(AttributeNameName, UmpSwiftPackageProduct),
                        new XAttribute(AttributeNameReplacesPod, UmpDependencyPod)));
                var success = AddOrUpdateSwiftPackageDependency(umpDependency);
                if (!success)
                {
                    MaxSdkLogger.UserWarning("Google CMP will not function. Unable to add GoogleUserMessagingPlatform dependency.");
                }
            }
            else
            {
                RemoveUmpDependency();
            }
        }

        /// <summary>
        /// Adds or replaces the UMP Swift package in the AppLovin Dependencies.xml file, and removes the UMP pod that
        /// older plugin versions added.
        /// </summary>
        /// <param name="newDependency">The remoteSwiftPackage element to add</param>
        /// <returns>Returns true if the file was successfully edited</returns>
        private static bool AddOrUpdateSwiftPackageDependency(XElement newDependency)
        {
            var dependenciesFilePath = AppLovinDependenciesFilePath;
            var dependenciesDocument = GetAppLovinDependenciesFile(dependenciesFilePath, AppLovinIntegrationManager.IsPluginInPackageManager);
            if (dependenciesDocument == null || dependenciesDocument.Root == null) return false;

            RemoveUmpElements(dependenciesDocument);
            dependenciesDocument.Root.Add(newDependency);
            return SaveDependenciesFile(dependenciesDocument, dependenciesFilePath);
        }

        /// <summary>
        /// Removes the UMP Swift package, and the UMP pod older plugin versions added, from the AppLovin Dependencies.xml file.
        /// </summary>
        private static void RemoveUmpDependency()
        {
            var dependenciesFilePath = AppLovinDependenciesFilePath;
            var dependenciesDocument = GetAppLovinDependenciesFile(dependenciesFilePath);
            if (dependenciesDocument == null || dependenciesDocument.Root == null) return;

            if (!RemoveUmpElements(dependenciesDocument)) return;

            SaveDependenciesFile(dependenciesDocument, dependenciesFilePath);
        }

        /// <summary>
        /// Removes every UMP dependency (Swift package or pod) from the document.
        /// </summary>
        /// <returns>True if anything was removed.</returns>
        private static bool RemoveUmpElements(XDocument dependenciesDocument)
        {
            var removed = false;
            foreach (var element in dependenciesDocument.Root.Elements(ElementNameRemoteSwiftPackage).ToList())
            {
                var url = element.Attribute(AttributeNameUrl);
                if (url == null || !url.Value.Equals(UmpSwiftPackageUrl, StringComparison.OrdinalIgnoreCase)) continue;

                element.Remove();
                removed = true;
            }

            while (RemoveDependency(dependenciesDocument, ElementNameIosPods, ElementNameIosPod, AttributeNameName, UmpDependencyPod))
            {
                removed = true;
            }

            // Drop an <iosPods> element the pod removal left empty.
            var iosPods = dependenciesDocument.Root.Element(ElementNameIosPods);
            if (iosPods != null && !iosPods.HasElements)
            {
                iosPods.Remove();
            }

            return removed;
        }

        public int callbackOrder
        {
            get { return CallbackOrder; }
        }
    }
}

#endif
