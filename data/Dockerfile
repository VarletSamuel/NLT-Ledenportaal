# The SQL files with the scripts that deploy, back up and restore the database.
# Same PostgreSQL version as the db service in the compose files.
FROM postgres:18-alpine
WORKDIR /data
COPY deploy.sh backup.sh restore.sh ./
COPY schema ./schema
COPY reference ./reference
COPY testdata ./testdata
RUN chmod -R a+rX /data && chmod 755 ./*.sh
USER postgres
ENTRYPOINT []
CMD ["/data/deploy.sh"]
