/********************************************************************************
* main.js                                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Loads the custom stylesheet and adds the GitHub navigation link. *
********************************************************************************/
// Load Pug.NET styles after the base theme without changing the upstream template.
const stylesheet = document.createElement('link')
stylesheet.rel = 'stylesheet'
stylesheet.href = new URL('pug.css', import.meta.url)
document.head.append(stylesheet)

export default {
  iconLinks: [
    {
      icon: 'github',
      href: 'https://github.com/Sholtee/pug',
      title: 'Pug.NET on GitHub'
    }
  ]
}
