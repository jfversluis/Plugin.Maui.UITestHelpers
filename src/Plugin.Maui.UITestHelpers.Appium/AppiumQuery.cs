using System.Diagnostics.CodeAnalysis;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using Plugin.Maui.UITestHelpers.Core;

namespace Plugin.Maui.UITestHelpers.Appium
{
	public class AppiumQuery : IQuery
	{
		const string ClassToken = "class";
		const string IdToken = "id";
		const string NameToken = "name";
		const string AccessibilityToken = "accessibilityid";
		const string QuerySeparatorToken = "&";
		const string IdQuery = IdToken + "={0}";
		const string NameQuery = NameToken + "={0}";
		const string AccessibilityQuery = AccessibilityToken + "={0}";
		const string XPathToken = "xpath";
		const string ClassQuery = ClassToken + "={0}";
		const string XPathQuery = XPathToken + "={0}";
		readonly string _queryStr;

		public AppiumQuery(string queryStr)
		{
			_queryStr = queryStr;
		}

		/// <summary>
		/// Creates a combined query: the elements matching <paramref name="queryStr"/> within the elements found by
		/// <paramref name="query"/>.
		/// </summary>
		/// <param name="query">The query to refine.</param>
		/// <param name="queryStr">The query part to search within the elements found by <paramref name="query"/>.</param>
		public AppiumQuery(AppiumQuery query, string queryStr)
		{
			_queryStr = string.Join(QuerySeparatorToken, query._queryStr, queryStr);
		}

		IQuery IQuery.ByClass(string classQuery)
		{
			return new AppiumQuery(this, string.Format(ClassQuery, classQuery));
		}

		IQuery IQuery.ById(string id)
		{
			return new AppiumQuery(this, string.Format(IdQuery, id));
		}

		IQuery IQuery.ByAccessibilityId(string id)
		{
			return new AppiumQuery(this, string.Format(AccessibilityQuery, id));
		}

		IQuery IQuery.ByName(string nameQuery)
		{
			return new AppiumQuery(this, string.Format(NameQuery, nameQuery));
		}

		IQuery IQuery.ByXPath(string xpath)
		{
			return new AppiumQuery(this, string.Format(XPathQuery, Uri.EscapeDataString(xpath)));
		}

		public static AppiumQuery ById(string id)
		{
			return new AppiumQuery(string.Format(IdQuery, id));
		}

		public static AppiumQuery ByName(string nameQuery)
		{
			return new AppiumQuery(string.Format(NameQuery, nameQuery));
		}

		public static AppiumQuery ByXPath(string xpath)
		{
			return new AppiumQuery(string.Format(XPathQuery, Uri.EscapeDataString(xpath)));
		}

		public static AppiumQuery ByAccessibilityId(string id)
		{
			return new AppiumQuery(string.Format(AccessibilityQuery, id));
		}

		public static AppiumQuery ByClass(string classQuery)
		{
			return new AppiumQuery(string.Format(ClassQuery, classQuery));
		}

		/// <summary>
		/// The root of the tree as a location path. Unlike an absolute path (<c>/</c>), it can be used within conditions
		/// regardless of the context node, and it also works with the Mac2 driver, which evaluates queries against the
		/// root element instead of a document, where absolute paths fail with "XQueryError:6 - invalid type".
		/// </summary>
		const string RootPath = "ancestor-or-self::node()[last()]";

		/// <summary>
		/// Returns this query as an XPath expression whose paths start at the root of the tree, to build relational
		/// queries such as parents, children and siblings from it.
		/// </summary>
		/// <remarks>
		/// An XPath query (e.g. from <see cref="ByXPath"/> or <c>app.Marked()</c>) is used as it is. The other strategies
		/// are translated to a condition on the attribute each platform uses for them; the attribute names hardly overlap
		/// between the platforms, so one condition covers all of them:
		/// <list type="bullet">
		/// <item><see cref="ById"/>: <c>resource-id</c>, also as "&lt;package&gt;:id/&lt;id&gt;" (Android), <c>name</c> (iOS),
		/// <c>AutomationId</c> (Windows), <c>identifier</c> (Mac)</item>
		/// <item><see cref="ByAccessibilityId"/>: <c>content-desc</c> (Android), <c>name</c> (iOS), <c>AutomationId</c>
		/// (Windows), <c>identifier</c> (Mac)</item>
		/// <item><see cref="ByName"/>: <c>name</c> (iOS), <c>Name</c> (Windows), <c>identifier</c> (Mac)</item>
		/// <item><see cref="ByClass"/>: the element type, i.e. the element's tag or its <c>class</c> (Android) or <c>type</c>
		/// (iOS) attribute, and <c>ClassName</c> (Windows)</item>
		/// </list>
		/// A combined query becomes a chain of steps, each searching within the elements found by the previous one, like
		/// <see cref="FindAll"/> does. A further XPath part must be relative to continue from the elements found so far,
		/// e.g. <c>.//x</c> or <c>./x</c>; otherwise the query can't be expressed as XPath.
		/// </remarks>
		/// <param name="xpath">The XPath expression.</param>
		/// <returns><c>true</c> when the query could be expressed as XPath.</returns>
		internal bool TryGetXPath([NotNullWhen(true)] out string? xpath)
		{
			xpath = null;

			foreach (string queryPart in _queryStr.Split(QuerySeparatorToken))
			{
				int separatorIndex = queryPart.IndexOf('=');
				if (separatorIndex <= 0)
				{
					return false;
				}

				string token = queryPart.Substring(0, separatorIndex).ToLowerInvariant();
				string value = queryPart.Substring(separatorIndex + 1);
				string? predicate = GetXPathPredicate(token, value);

				if (xpath is null)
				{
					// the first part searches the whole tree
					if (token == XPathToken)
					{
						xpath = AnchorAtRoot(Uri.UnescapeDataString(value));
					}
					else if (predicate is not null)
					{
						xpath = $"{RootPath}//*[{predicate}]";
					}
					else
					{
						return false;
					}
				}
				else
				{
					// a further part searches within the elements found so far
					if (token == XPathToken)
					{
						string relativeXPath = Uri.UnescapeDataString(value);
						if (!relativeXPath.StartsWith("./", StringComparison.Ordinal) || SplitTopLevelUnion(relativeXPath).Count() > 1)
						{
							return false;
						}

						xpath = $"({xpath}){relativeXPath.Substring(1)}";
					}
					else if (predicate is not null)
					{
						xpath = $"({xpath})//*[{predicate}]";
					}
					else
					{
						return false;
					}
				}
			}

			return xpath is not null;
		}

		/// <summary>
		/// Returns the XPath condition for a query strategy other than XPath, see <see cref="TryGetXPath"/>.
		/// </summary>
		static string? GetXPathPredicate(string token, string value)
		{
			string literal = AppiumApp.ToXPathLiteral(value);

			return token switch
			{
				IdToken => $"@resource-id={literal} or substring-after(@resource-id, ':id/')={literal} or @name={literal} or @AutomationId={literal} or @identifier={literal}",
				AccessibilityToken => $"@content-desc={literal} or @name={literal} or @AutomationId={literal} or @identifier={literal}",
				NameToken => $"@name={literal} or @Name={literal} or @identifier={literal}",
				ClassToken => $"local-name()={literal} or @class={literal} or @type={literal} or @ClassName={literal}",
				_ => null,
			};
		}

		/// <summary>
		/// Returns the XPath with each of its paths starting at the root of the tree (<c>//x</c> becomes
		/// <c>ancestor-or-self::node()[last()]//x</c>), so the same expression can be used as a query and within a
		/// condition. Each operand of a union at the top level is anchored.
		/// </summary>
		static string AnchorAtRoot(string xpath)
		{
			return string.Join(" | ", SplitTopLevelUnion(xpath).Select(operand =>
			{
				string trimmed = operand.Trim();
				int start = 0;
				while (start < trimmed.Length && trimmed[start] == '(')
				{
					start++;
				}

				string path = trimmed.Substring(start);

				if (path.StartsWith(RootPath, StringComparison.Ordinal))
				{
					// already anchored, e.g. a relational query built from another one
				}
				else if (path.StartsWith('/'))
				{
					path = RootPath + path;
				}
				else if (path.StartsWith("./", StringComparison.Ordinal))
				{
					path = RootPath + path.Substring(1);
				}
				else
				{
					path = RootPath + "/" + path;
				}

				return trimmed.Substring(0, start) + path;
			}));
		}

		/// <summary>
		/// Splits an XPath at the union operators <c>|</c> at its top level, i.e. outside of parentheses, brackets and
		/// string literals.
		/// </summary>
		static IEnumerable<string> SplitTopLevelUnion(string xpath)
		{
			int depth = 0;
			int operandStart = 0;
			char quote = '\0';

			for (int i = 0; i < xpath.Length; i++)
			{
				char c = xpath[i];

				if (quote != '\0')
				{
					if (c == quote)
					{
						quote = '\0';
					}
				}
				else if (c is '\'' or '"')
				{
					quote = c;
				}
				else if (c is '(' or '[')
				{
					depth++;
				}
				else if (c is ')' or ']')
				{
					depth--;
				}
				else if (c == '|' && depth == 0)
				{
					yield return xpath.Substring(operandStart, i - operandStart);
					operandStart = i + 1;
				}
			}

			yield return xpath.Substring(operandStart);
		}

		/// <summary>
		/// Returns the first element matching the query, or <c>null</c> when there's none.
		/// </summary>
		/// <param name="appiumApp">The app to search.</param>
		/// <returns>The element, or <c>null</c>.</returns>
#nullable disable
		public IUIElement FindElement(AppiumApp appiumApp)
		{
			var foundElement = FindAll(appiumApp)
				.FirstOrDefault();

			return foundElement is null ? null : new AppiumDriverElement(foundElement, appiumApp);
		}
#nullable enable

		/// <summary>
		/// Returns the elements matching the query.
		/// </summary>
		/// <param name="appiumApp">The app to search.</param>
		/// <returns>The elements, in the order they were found.</returns>
		public IReadOnlyCollection<IUIElement> FindElements(AppiumApp appiumApp)
		{
			return FindAll(appiumApp)
				.Select(e => new AppiumDriverElement(e, appiumApp))
				.ToList();
		}

		/// <summary>
		/// Returns the elements matching the query within the given element.
		/// </summary>
		/// <param name="element">The element to search within.</param>
		/// <param name="appiumApp">The app.</param>
		/// <returns>The elements, in the order they were found.</returns>
		public IReadOnlyCollection<IUIElement> FindElements(AppiumElement element, AppiumApp appiumApp)
		{
			return FindAll(appiumApp, element)
				.Select(e => new AppiumDriverElement(e, appiumApp))
				.ToList();
		}

		/// <summary>
		/// Returns the first element matching the query within the given element.
		/// </summary>
		/// <param name="element">The element to search within.</param>
		/// <param name="appiumApp">The app.</param>
		/// <returns>The element.</returns>
		/// <exception cref="NoSuchElementException">Thrown when no element matches the query.</exception>
		public IUIElement FindElement(AppiumElement element, AppiumApp appiumApp)
		{
			var foundElement = FindAll(appiumApp, element)
				.FirstOrDefault()
				?? throw new NoSuchElementException($"No element matches the query '{_queryStr}'");

			return new AppiumDriverElement(foundElement, appiumApp);
		}

		/// <summary>
		/// Runs the parts of the query one after another: the first part searches the app, or within the given
		/// element; each further part of a combined query searches within all the elements found by the previous
		/// part. Elements found several times are returned once.
		/// </summary>
		/// <param name="appiumApp">The app to search.</param>
		/// <param name="element">The element to search within, or <c>null</c> to search the whole app.</param>
		/// <returns>The elements found by the last part, in the order they were found.</returns>
		IReadOnlyList<AppiumElement> FindAll(AppiumApp appiumApp, AppiumElement? element = null)
		{
			string[] parts = _queryStr.Split(QuerySeparatorToken);
			ISearchContext context = element is null ? appiumApp.Driver : element;

			IReadOnlyList<AppiumElement> foundElements = context
				.FindElements(GetQueryBy(parts[0]))
				.Cast<AppiumElement>()
				.ToList();

			for (int i = 1; i < parts.Length && foundElements.Count > 0; i++)
			{
				By queryBy = GetQueryBy(parts[i]);

				// an element can be found within several elements, e.g. within nested layouts
				foundElements = foundElements
					.SelectMany(e => e.FindElements(queryBy))
					.Cast<AppiumElement>()
					.Distinct()
					.ToList();
			}

			return foundElements;
		}

		/// <summary>
		/// Returns the locator for a single query part, e.g. <c>id=MyButton</c>.
		/// </summary>
		static By GetQueryBy(string queryPart)
		{
			int separatorIndex = queryPart.IndexOf('=');
			if (separatorIndex <= 0)
			{
				throw new ArgumentException($"Invalid query part '{queryPart}'");
			}

			return GetQueryBy(queryPart.Substring(0, separatorIndex), queryPart.Substring(separatorIndex + 1));
		}

		private static By GetQueryBy(string token, string value)
		{
			return token.ToLowerInvariant() switch
			{
				ClassToken => MobileBy.ClassName(value),
				NameToken => MobileBy.Name(value),
				AccessibilityToken => MobileBy.AccessibilityId(value),
				IdToken => MobileBy.Id(value),
				XPathToken => MobileBy.XPath(Uri.UnescapeDataString(value)),
				_ => throw new ArgumentException("Unknown query type"),
			};
		}
	}
}
