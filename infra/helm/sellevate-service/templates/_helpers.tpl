{{- define "sellevate-service.name" -}}
{{- default .Release.Name .Values.nameOverride | trunc 63 | trimSuffix "-" -}}
{{- end -}}

{{- define "sellevate-service.labels" -}}
{{ include "sellevate-service.selectorLabels" . }}
app.kubernetes.io/component: {{ .Values.component }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
{{- end -}}

{{- define "sellevate-service.selectorLabels" -}}
app.kubernetes.io/name: {{ include "sellevate-service.name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{- define "sellevate-service.image" -}}
{{- if not (has .Values.component (list "api" "codex" "migrate")) -}}
{{- fail "component должен быть api, codex или migrate" -}}
{{- end -}}
{{- if or (hasKey .Values "env") (hasKey .Values "service") (hasKey .Values "containerPort") -}}
{{- fail "Используйте актуальный профиль из infra/helm/values без старых переопределений" -}}
{{- end -}}
{{- if eq .Values.envFromSecret .Values.migrationSecret -}}
{{- fail "Для миграции и приложения нужны разные Secret" -}}
{{- end -}}
{{- if and (eq .Values.component "codex") (eq .Values.envFromSecret "api-secrets") -}}
{{- fail "Выберите values/codex.yaml с отдельным Secret адаптера" -}}
{{- end -}}
{{- if eq .Values.image.tag "latest" -}}
{{- fail "Укажите проверенную версию образа вместо latest" -}}
{{- end -}}
{{- printf "%s:%s" (required "Нужен image.repository" .Values.image.repository) (required "Нужен image.tag" .Values.image.tag) -}}
{{- end -}}
