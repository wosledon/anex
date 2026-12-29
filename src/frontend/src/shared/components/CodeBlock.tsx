// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified for the soot and lime console redesign (2026-12-23).
// Modified to report clipboard failures and support insecure-context fallback (2026-12-29).

import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { AppButton } from '../../components/ui/AppButton'
import { useSnackbar } from '../../components/ui/SnackbarProvider'
import { tokens } from '../../theme/tokens'
import { useI18n } from '../i18n'
import { copyTextToClipboard } from '../clipboard'

export function CodeBlock({ code, language = 'bash' }: { code: string; language?: string }) {
  const { showSnackbar } = useSnackbar()
  const { t } = useI18n()
  return (
    <Box
      sx={{
        position: 'relative',
        bgcolor: 'background.default',
        color: 'text.primary',
        border: 1,
        borderColor: 'divider',
        borderRadius: 1.5,
        p: 2.5,
        overflow: 'auto',
      }}
    >
      <AppButton
        size="small"
        color="inherit"
        variant="outlined"
        sx={{ position: 'absolute', right: 8, top: 8 }}
        onClick={() => {
          void copyTextToClipboard(code).then((copied) => {
            showSnackbar(
              copied ? t('Copied to clipboard.') : t('Unable to copy. Select the text and copy it manually.'),
              copied ? 'success' : 'error',
            )
          })
        }}
      >
        {t('Copy')}
      </AppButton>
      <Typography
        component="pre"
        sx={{
          m: 0,
          pr: 7,
          fontFamily: tokens.font.mono,
          fontSize: 12,
          lineHeight: 1.7,
          whiteSpace: 'pre-wrap',
          wordBreak: 'break-word',
        }}
        aria-label={t('{language} example', { language })}
      >
        {code}
      </Typography>
    </Box>
  )
}
