// url=https://www.figma.com/design/aIhr5NuRJqAv4vBLfxOMny/Bastion-Design?node-id=51-2658
// source=src/Bastion.App/Views/HomePage.xaml
// component=HomePage (Suggestions)
import figma from 'figma'

// The Suggestions card is part of HomePage.xaml, bound to HomeViewModel: the
// Services, Apps and Startup lines show only with a count above zero, and each link runs
// ReviewServicesCommand, ReviewAppsCommand or ReviewStartupCommand. It has no properties
// besides Mode, which theme resources follow.
export default {
  example: figma.code`<!-- See the Suggestions card in Views/HomePage.xaml, bound to HomeViewModel.HasSuggestionsCard, ServicesSuggestion, AppsSuggestion and StartupSuggestion. -->`,
  id: 'suggestions-card',
  metadata: { nestable: false }
}
